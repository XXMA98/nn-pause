using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Threading;
class Watch {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT r);
 struct RECT { public int x,y,right,bottom; }
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int n);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
 [DllImport("user32.dll")] static extern void mouse_event(uint f,uint x,uint y,uint d,UIntPtr e);
 static IntPtr win;
 static RECT r;
 static int owner,w,h;
 static int Id(IntPtr a){int i;GetWindowThreadProcessId(a,out i);return i;}
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static bool Key(int k){return GetAsyncKeyState(k)<0;}
 // An exit in another Windows session must never start a local pause.
 // Mixed or unreadable snapshots also veto an operation already in progress.
 enum GameState { Absent, Here, Blocked }
 static GameState ClassifyGames(int current,int count,Func<int,int> readSession){
 try{
 for(int i=0;i<count;i++)if(readSession(i)!=current)return GameState.Blocked;
 return count==0?GameState.Absent:GameState.Here;
 }catch(InvalidOperationException){return GameState.Blocked;}
 catch(System.ComponentModel.Win32Exception){return GameState.Blocked;}
 catch(UnauthorizedAccessException){return GameState.Blocked;}
 }
 static GameState ReadGames(){
 Process[] games;
 try{games=Process.GetProcessesByName("TslGame");}
 catch(InvalidOperationException){return GameState.Blocked;}
 catch(System.ComponentModel.Win32Exception){return GameState.Blocked;}
 catch(UnauthorizedAccessException){return GameState.Blocked;}
 try{return ClassifyGames(sessionId,games.Length,i=>games[i].SessionId);}
 finally{foreach(Process game in games)game.Dispose();}
 }
 static bool GameBlocksInput(){return ReadGames()!=GameState.Absent;}
 sealed class ExitDetector {
 public GameState Previous { get; private set; }
 public bool Sample(GameState next){
 bool exited=Previous==GameState.Here&&next==GameState.Absent;
 Previous=next;
 return exited;
 }
 }
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr a,out RECT z);
 [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr a,ref Point p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr a,uint f);
 static Point origin;
 static System.Collections.Generic.Dictionary<string,string[]> shapes=new System.Collections.Generic.Dictionary<string,string[]>();
 static readonly object logGate=new object();
 const string VersionTag="1.0.3";
 static readonly string runId=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
 static string caseId="",casePath="",outcome="",lastScene="",lastStop="",nnVersion="未知";
 static int serial,attemptNumber,clickCount,pauseCount;
 static volatile string writeFault="";
 static readonly System.Text.Encoding utf=new System.Text.UTF8Encoding(true);
 static readonly System.Collections.Generic.Queue<string> context=new System.Collections.Generic.Queue<string>();
 static string Safe(string msg){
 if(msg==null)return "";
 foreach(string path in new string[]{homeDir,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),client}){
 if(!String.IsNullOrEmpty(path))msg=msg.Replace(path,"[本机路径]");
 }
 return msg.Replace("\r"," ").Replace("\n"," ");
 }
 static string ErrorText(Exception e){
 return e.GetType().Name+" · "+(e.TargetSite==null?"未知位置":e.TargetSite.Name);
 }
 static void Append(string path,string line){
 try{File.AppendAllText(path,line+Environment.NewLine,utf);}
 catch(Exception ex){writeFault="日志写入失败 · "+ex.GetType().Name;}
 }
 static void WriteEvent(string kind,string message){
 try{lock(logGate){
 string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" ["+VersionTag+"] ["+
 (caseId==""?"启动 "+runId:caseId+" +"+round.ElapsedMilliseconds+"ms #"+attemptNumber)+"] "+kind+" | "+Safe(message);
 try{
 if(File.Exists("status.log")&&new FileInfo("status.log").Length>=2097152){
 if(File.Exists("previous.log"))File.Delete("previous.log");File.Move("status.log","previous.log");
 }
 }catch(Exception ex){writeFault="日志轮换失败 · "+ex.GetType().Name;}
 Append("status.log",line);
 if(casePath!="")Append(casePath,line);
 else{context.Enqueue(line);while(context.Count>12)context.Dequeue();}
 }}catch(Exception ex){writeFault="记录失败 · "+ex.GetType().Name;}
 }
 static void Log(string s){status=s;WriteEvent("状态",s);}
 static void Note(string s){WriteEvent("诊断",s);}
 static string Info(){
 return "助手 "+VersionTag+" · NN "+nnVersion+" · "+(Environment.Is64BitOperatingSystem?"64":"32")+" 位 Windows · 显示器 "+Screen.AllScreens.Length+
 " · 空闲 "+IdleMs/1000+" 秒 · 提醒 "+LimitMs/1000+" 秒 · 成功通知 "+(successNotice?"开":"关");
 }
 static string[] Cases(){
 if(!Directory.Exists("Reports")||!UsableFolder())return new string[0];
 string[] a=Array.FindAll(Directory.GetFiles("Reports","NN-*.txt"),delegate(string path){
 return System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),@"^NN-\d{8}-\d{6}-\d{3}-\d{3,}\.txt$")&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
 });
 Array.Sort(a,StringComparer.Ordinal);Array.Reverse(a);return a;
 }
 static bool UsableFolder(){
 return !Directory.Exists("Reports")||(File.GetAttributes("Reports")&FileAttributes.ReparsePoint)==0;
 }
 static void BeginReport(){
 lock(logGate){
 caseId=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+(++serial).ToString("D3");
 attemptNumber=clickCount=pauseCount=0;lastScene=lastStop="";outcome="未确认暂停";
 try{
 Check(UsableFolder(),"诊断目录异常");Directory.CreateDirectory("Reports");
 string path=Path.Combine("Reports","NN-"+caseId+".txt");
 File.WriteAllText(path,"NN 退游助手 · "+(manualRound?"手动补停":"自动退游")+" · "+caseId+Environment.NewLine+
 Info()+Environment.NewLine+"开始时最小化="+originalMini+" · 本次启动="+runId+Environment.NewLine+
 "记录的是界面状态，未查询服务器余额。"+Environment.NewLine+Environment.NewLine+
 "开始前的事件"+Environment.NewLine+String.Join(Environment.NewLine,context.ToArray())+Environment.NewLine+
 Environment.NewLine+"处理经过"+Environment.NewLine,utf);
 casePath=path;
 string[] files=Cases();
 for(int i=20;i<files.Length;i++){
 if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(files[i]),@"^NN-\d{8}-\d{6}-\d{3}-\d{3,}\.txt$"))File.Delete(files[i]);
 }
 }catch(Exception ex){writeFault="单次报告保存失败 · "+ex.GetType().Name;}
 WriteEvent("开始",manualRound?"手动请求":"保护期 15 秒，期间重新启动将取消本轮");
 }}
 static void EndReport(){
 lock(logGate){
 WriteEvent("结束",outcome+" · 尝试 "+attemptNumber+" 轮 · 发出点击 "+clickCount+" 次，其中暂停 "+pauseCount+
 " 次 · 发出提醒="+reminder+" · 最后界面="+lastScene+" · 最后异常或中断="+(lastStop==""?"无":lastStop));
 lastSummary=BuildSummary();
 casePath=caseId="";
 }}
 static string View(){
 return "窗口="+w+"×"+h+" · 识别比例="+S(100)+"% · 前台="+(GetForegroundWindow()==win)+
 " · 最小化="+IsIconic(win)+" · 遮挡检测次数="+blocked+" · 识别到="+String.Join(",",new System.Collections.Generic.List<string>(hits.Keys).ToArray());
 }
 // No raw strings from reports, process metadata, paths, exception messages or UI status.
 static string lastSummary="";
 static string PublicResult(string value){
 switch(value){
 case "已发送暂停且界面确认":return "点击后界面确认";
 case "界面已暂停，本轮未发送暂停":return "原已暂停";
 case "已取消 · 游戏重新启动":return "重连取消";
 case "已取消 · 无法确认游戏会话":return "游戏会话不明取消";
 case "已取消 · 按下 Esc":return "手动取消";
 case "已取消 · NN 窗口已关闭或更换":return "窗口变化取消";
 default:return "未确认";
 }
 }
 static string PublicScene(string value){
 switch(value){
 case "部分区域被遮挡":return "有遮挡";
 case "待手动确认":return "需手动确认";
 case "等待时长明细收起":return "等待面板";
 case "暂停时长":case "确定暂停":return "暂停按钮或对话框";
 case "已完成":return "已显示开启时长";
 case "结束游戏":case "结束列表加速":case "继续":case "停止加速并结束游戏 · 继续":return "结束加速";
 case "展开管理":return "管理入口";
 case "":return "尚未识别";
 default:return "其他或未识别";
 }
 }
 static string BuildSummary(){
 return String.Format(System.Globalization.CultureInfo.InvariantCulture,
 "NN 退游助手 {0} · 诊断摘要{1}触发方式：{2}{1}界面判断：{3}{1}最后场景：{4}{1}"+
 "尝试轮数：{5}，发出点击：{6}，其中暂停：{7}{1}已请求提醒：{8}{1}未查询服务器余额。{1}",
 VersionTag,Environment.NewLine,manualRound?"手动":"自动",PublicResult(outcome),
 PublicScene(lastScene),attemptNumber,clickCount,pauseCount,reminder?"是":"否");
 }
 static string SummaryForExport(){
 lock(logGate){
 // Never substitute a previous report while a new operation is running.
 return working||inRound||caseId!=""?"":lastSummary;
 }}
 static void Export(){
 try{
 string text=SummaryForExport();
 if(text==""){
 MessageBox.Show("本次启动后尚无可导出的已结束记录，或当前操作尚未结束。","退游诊断");
 return;
 }
 if(MessageBox.Show(text+Environment.NewLine+"仅保存上述摘要到本机，不会自动发送。是否继续？",
 "预览诊断摘要",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 using(SaveFileDialog dlg=new SaveFileDialog()){
 dlg.Title="保存退游诊断摘要";dlg.FileName="NN-Pause-summary.txt";dlg.DefaultExt="txt";dlg.Filter="文本文件|*.txt";
 dlg.InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);dlg.RestoreDirectory=true;
 if(dlg.ShowDialog()==DialogResult.OK)File.WriteAllText(dlg.FileName,text,utf);
 }
 }catch(Exception e){MessageBox.Show(ErrorText(e),"诊断导出失败");}
 }
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr a,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr a);
 static void Guard(){
 Point p=Point.Empty;
 if(cancellation!=null&&(Stop()||GetForegroundWindow()!=win))throw new Shift(cancellation.Reason??"NN 已失去前台");
 Check(Id(win)==owner,"绑定失效，请重启助手");
 Check(IsWindowVisible(win)&&!IsIconic(win),"NN 已隐藏或最小化");
 Check(GetClientRect(win,out r)&&ClientToScreen(win,ref p),"无法获取 NN 位置");
 if(p!=origin)throw new Shift("窗口位置变化");
 if(r.right!=w||r.bottom!=h)throw new Shift("窗口大小变化");
 if(cancellation==null)Check(!Key(27),"已取消");
 }
 static Point At(int x,int y){return new Point(origin.X+x,origin.Y+y);}
 static bool Own(Point p){return GetAncestor(WindowFromPoint(p),2)==win;}
 // Sample corners, edge midpoints and center, including the actual matched offset.
 static bool AreaClear(Point start,int width,int height,Func<Point,bool> owns){
 if(width<1||height<1)return false;
 for(int j=0;j<3;j++)for(int i=0;i<3;i++){
 Point p=new Point(start.X+(i==2?width-1:i*width/2),start.Y+(j==2?height-1:j*height/2));
 if(!owns(p))return false;
 }
 return true;
 }
 static int blocked;
 static string blockReason="";
 static double scale=1;
 static int S(int n){return (int)Math.Round(n*scale);}
 static void Calibrate(){
 double old=scale;
 foreach(double v in new double[]{old,1,1.25,1.5,1.75,2}){
 scale=v;
 if(M("logo")&&(M("home")||M("panel")))return;
 }
 scale=old;
 }

 static System.Collections.Generic.Dictionary<string,Point> hits=new System.Collections.Generic.Dictionary<string,Point>();
 static Point Target(string state,int x,int y){
 string key="";
 switch(state){
 case "结束游戏":key=hits.ContainsKey("bottom")?"bottom":"plain";break;
 case "结束列表加速":key="end";break;
 case "停止加速并结束游戏 · 继续":key="dlgWideGo";break;
 case "继续":key="dlgGo";break;
 case "展开管理":key=hits.ContainsKey("idleTab")?"idleTab":"tab";break;
 case "暂停时长":key="pause";break;
 case "确定暂停":key="ok";break;
 }
 Point match;
 if(hits.TryGetValue(key,out match))return At(match.X,match.Y);
 throw new Shift();
 }
 static bool M(string name){
 string[] s=shapes[name];
 int x=int.Parse(s[1]),y=int.Parse(s[2]),a=int.Parse(s[3]),b=int.Parse(s[4]),t=int.Parse(s[5]);
 if(name.StartsWith("idle")||name=="plain")y+=(int)Math.Round(h/scale)-900;
 if(name=="tab"||name=="bottom")y+=(int)Math.Round(h/scale)-1400;
 if(name.StartsWith("dlg")||name=="box"||name=="title"||name=="warning"||name=="ok"){x+=(int)Math.Round(w/(2*scale))-640;y+=(int)Math.Round(h/(2*scale))-(name.StartsWith("dlg")?450:700);}
 int d=Math.Min(18,Math.Min(Math.Min(x,y),Math.Min((int)(w/scale)-x-a,(int)(h/scale)-y-b)));if(d<0)return false;
 int width=a+d*2,height=b+d*2;
 if(x<d||y<d||x+a+d>w||y+b+d>h)return false;
 if(!Own(At(S(x),S(y)))||!Own(At(S(x+a-1),S(y+b-1)))||!Own(At(S(x+a/2),S(y+b/2)))){blocked++;return false;}
 using(Bitmap im=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
 using(Graphics g=Graphics.FromImage(im)){
 if(scale==1)g.CopyFromScreen(At(x-d,y-d),Point.Empty,im.Size);
 else using(Bitmap big=new Bitmap(S(width),S(height))){
 using(Graphics src=Graphics.FromImage(big))src.CopyFromScreen(At(S(x-d),S(y-d)),Point.Empty,big.Size);
 g.DrawImage(big,new Rectangle(0,0,width,height));
 }}
 var data=im.LockBits(new Rectangle(0,0,width,height),System.Drawing.Imaging.ImageLockMode.ReadOnly,im.PixelFormat);
 byte[] raw=new byte[width*height*4];
 try{Marshal.Copy(data.Scan0,raw,0,raw.Length);}finally{im.UnlockBits(data);}
 int max=(int)(a*b*((name=="pause"||name=="off"||name=="idleTab")?0.055:0.085));
 if(scale!=1){
 if(name=="pause"||name=="off")max=(int)(a*b*0.069);
 if(name=="idleBottom"||name=="pubg"||name=="dlgWideText")max=(int)(a*b*0.109);
 }
 for(int pass=0;pass<2;pass++)
 for(int k=0;k<=d*2;k++)for(int l=0;l<=d*2;l++){
 if((pass==0)!=(k<=20&&l<=20))continue;
 int i=d+((l%2==0)?l/2:-(l+1)/2),j=d+((k%2==0)?k/2:-(k+1)/2);
 int q=4*((j+((name=="bottom"||name=="idleBottom")?12:2))*width+i+((name=="bottom"||name=="idleBottom")?25:2));
 int red=raw[q+2],green=raw[q+1];
 if((name=="pause"||name=="plain"||name=="bottom"||name=="end")&&!(red>145&&red-green>75))continue;
 if((name=="off"||name=="start"||name=="idleBottom")&&(red>90||green>90))continue;
 int bad=0;
 for(int row=0;row<b&&bad<=max;row++){
 int p=4*((row+j)*width+i)+1;
 for(int col=0;col<a;col++,p+=4)if((raw[p]>t)!=(s[6][row*a+col]=='1'))bad++;
 }
 if(bad<=max){
 if(!AreaClear(At(S(x+i-d),S(y+j-d)),S(a),S(b),Own)){blocked++;return false;}
 hits[name]=new Point(S(x+i-d+a/2),S(y+j-d+b/2));return true;
 }
 }
 return false;
 }}
 class Shift:Exception{public Shift():base("输入或窗口发生变化"){} public Shift(string reason):base(reason){}}
 [StructLayout(LayoutKind.Sequential)] struct Input {public uint size,time;}
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input v);
 static uint Stamp(){
 Input v=new Input();v.size=8;
 Check(GetLastInputInfo(ref v),"无法检测输入");return v.time;
 }
 static volatile bool inRound,pausedByUs,sentEnd,successNotice=true,reminder;
 static bool originalMini,manualRound;
 static int countAuto;
 static volatile string lastResult="暂无自动暂停记录";
 static string pendingTip;
 static Stopwatch round=new Stopwatch();
 static int remindAt,finishAt;
 static bool Busy(){return editing||Key(1)||Key(2)||Key(4)||Key(16)||Key(17)||Key(18);}
 static bool Quiet(){return !Busy()&&unchecked((uint)Environment.TickCount-Stamp())>=IdleMs;}
 static void Deadline(){
 if(round.ElapsedMilliseconds>=finishAt)throw new TimeoutException();
 }
 // Owned by the monitor thread. An observed cancellation survives all retry slots.
 sealed class Cancellation {
 public string Reason { get; private set; }
 public bool Observe(GameState game,bool escape,bool sameOwner){
 if(Reason==null)Reason=game==GameState.Blocked?"无法确认游戏会话":
 game==GameState.Here?"游戏重新启动":escape?"按下 Esc":!sameOwner?"NN 窗口已关闭或更换":null;
 return Reason!=null;
 }
 }
 static Cancellation cancellation;
 static bool Stop(){
 if(cancellation.Reason==null){
 GameState game=ReadGames();bool escape=Key(27);
 if(!cancellation.Observe(game,escape,Id(win)==owner))return false;
 }
 string why=cancellation.Reason;
 if(why!=lastStop)Note("停止操作 · "+why);
 lastStop=why;outcome="已取消 · "+why;return true;
 }
 static bool WaitIdle(){
 long started=round.ElapsedMilliseconds,next=started+1000;
 while(!Stop()){
 Deadline();
 if(Quiet()){if(round.ElapsedMilliseconds-started>=1000)Note("连续空闲已满足 · 等待 "+(round.ElapsedMilliseconds-started)+"ms");return true;}
 if(round.ElapsedMilliseconds>=next){
 Note("等待空闲 · 距上次输入 "+unchecked((uint)Environment.TickCount-Stamp())+"ms · 需要 "+IdleMs+"ms · 设置窗口打开="+editing);
 next=round.ElapsedMilliseconds+10000;
 }
 Thread.Sleep(100);
 }
 return false;
 }
 static string State(){
 Guard();blocked=0;blockReason="";hits.Clear();
 string scene=ReadScene();
 return blocked>0?"部分区域被遮挡":scene;
 }
 static string ReadScene(){
 if(M("dlgWideHead")&&M("dlgWideText")&&M("dlgWideGo"))return sentEnd?"停止加速并结束游戏 · 继续":"待手动确认";
 if(M("dlgHead")&&M("dlgText")&&M("dlgGo"))return sentEnd?"继续":"待手动确认";
 if(M("box")&&M("title")&&M("warning")&&M("ok"))return pausedByUs?"确定暂停":"待手动确认";
 bool panel=M("panel"), pub=panel&&M("pubg"), home=!panel&&M("home");
 bool active=M("bottom")||M("plain");
 if(panel&&!pub&&M("tab")&&active)return "等待时长明细收起";
 if(active&&(home||pub))return "结束游戏";
 if(pub&&M("end"))return "结束列表加速";
 if(pub&&M("start")){
 if(M("off"))return "已完成";
 if(M("pause")&&M("idleBottom")&&!OtherActive())return "暂停时长";
 }
 if(home&&(M("idleTab")||M("tab")))return "展开管理";
 return "无法排除其他加速或界面变化";
 }
 static bool OtherActive(){
 // Look for a second red control in a visible game row.
 for(int y=453;y<Math.Min(1100,(int)(h/scale)-115);y+=92){
 Point p=At(S(230),S(y-11));
 if(!AreaClear(p,S(96),S(22),Own)){blockReason="其他游戏按钮区域被遮挡 y="+y;return true;}
 using(Bitmap b=new Bitmap(S(96),S(22))){
 using(Graphics g=Graphics.FromImage(b))g.CopyFromScreen(p,Point.Empty,b.Size);
 int red=0,n=0;
 for(int j=0;j<b.Height;j+=4)for(int i=0;i<b.Width;i+=4){
 Color c=b.GetPixel(i,j);n++;if(c.R>135&&c.R-c.G>70&&c.R-c.B>50)red++;
 }
 if(red*2>n){blockReason="可能还有其他加速 y="+y+" 红色占比="+(red*100/n)+"%";return true;}
 }}
 return false;
 }
 // Final check covers only the already validated control, at its actual screen position.
 static bool PausePixels(Bitmap b,out string reason){
 string mask=shapes["pause"][6];
 int red=0,edge=0,white=0,matched=0,ink=0;
 for(int y=0;y<26;y++)for(int x=0;x<74;x++){
 Color c=b.GetPixel(x,y);
 if(x<5||x>=69||y<3||y>=23){
 edge++;
 if(c.R>=125&&c.R-c.G>=60&&c.R-c.B>=48)red++;
 }
 bool light=c.G>=165&&c.B>=145&&c.R>=170;
 bool glyph=mask[y*74+x]=='1';
 if(light)white++;
 if(glyph)ink++;
 if(light&&glyph)matched++;
 }
 int score=200*matched/Math.Max(1,white+ink);
 reason="红底 "+(100*red/edge)+"% · 文字 "+score+"%";
 return red*100>=edge*80&&score>=70;
 }
 static bool PauseLocal(Point p,out string reason){
 int width=S(74),height=S(26);
 Point start=new Point(p.X-S(37),p.Y-S(13));
 reason="按钮区域被遮挡";
 if(!AreaClear(start,width,height,Own)||!Own(p))return false;
 using(Bitmap raw=new Bitmap(width,height))
 using(Bitmap normalized=new Bitmap(74,26)){
 using(Graphics g=Graphics.FromImage(raw))g.CopyFromScreen(start,Point.Empty,raw.Size);
 if(width==74&&height==26)return PausePixels(raw,out reason);
 using(Graphics g=Graphics.FromImage(normalized))g.DrawImage(raw,new Rectangle(0,0,74,26));
 return PausePixels(normalized,out reason);
 }
 }
 static void CheckPointer(Point p){
 Guard();
 if(blocked>0)throw new Shift("识别区域被遮挡");
 if(Busy())throw new Shift("按键、鼠标键或设置窗口正在使用");
 if(Cursor.Position!=p)throw new Shift("鼠标位置已改变");
 if(Stamp()!=stamp)throw new Shift("系统输入时间已改变");
 if(!Own(p))throw new Shift("按钮被其他窗口覆盖");
 Deadline();
 }
 static bool Click(string expected,int x,int y){
 Guard();Point p=Target(expected,x,y);
 bool pause=expected=="暂停时长";
 Note("准备核对 · "+expected+" · 窗口内目标 ("+(p.X-origin.X)+","+(p.Y-origin.Y)+")");
 if(pause){
 Thread.Sleep(240);
 string before=State();
 if(before!=expected){Log("暂停前复核未通过 · "+before);return false;}
 Point second=Target(expected,x,y);
 if(Math.Abs(second.X-p.X)>2||Math.Abs(second.Y-p.Y)>2)throw new Shift("暂停按钮位置尚未稳定");
 p=second;
 }
 Guard();
 if(GetForegroundWindow()!=win||Busy()||Stamp()!=stamp||!Own(p))throw new Shift("定位时有输入、窗口遮挡或游戏重启");
 MovePointer(p);
 if(pause){
 string detail="";
 int stable=0;
 for(int i=0;i<5;i++){
 Thread.Sleep(i==0?180:100);CheckPointer(p);
 if(PauseLocal(p,out detail))stable++;else stable=0;
 if(stable==2)break;
 }
 Note("暂停按钮连续通过 "+stable+" 帧 · "+detail);
 if(stable<2){Log("未点击 · 悬停后按钮未通过复核 · "+detail);return false;}
 if(!M("panel")){Log("未点击 · 游戏管理面板被遮挡");return false;}
 if(M("off")){Log("未点击 · 当前已显示开启时长");return false;}
 if(!M("idleBottom")){Log("未点击 · 底部启动游戏按钮已变化");return false;}
 if(OtherActive()){Log("未点击 · "+blockReason);return false;}
 if(!PauseLocal(p,out detail)){Log("未点击 · 最后复核变化 · "+detail);return false;}
 }else{
 Thread.Sleep(160);
 string now=State();
 if(now!=expected){Log("未点击 · "+expected+" 悬停后变为 "+now);return false;}
 Point next=Target(expected,x,y);
 if(Math.Abs(next.X-p.X)>5||Math.Abs(next.Y-p.Y)>5)throw new Shift("按钮中心移动");
 }
 CheckPointer(p);
 mouse_event(6,0,0,0,UIntPtr.Zero);
 stamp=Stamp();
 clickCount++;if(pause)pauseCount++;
 Log("已发送点击 · "+expected+" · 窗口内 ("+(p.X-origin.X)+","+(p.Y-origin.Y)+")");
 if(pause){
 Thread.Sleep(750);
 if(Stamp()==stamp&&!Busy()&&Own(p)&&!IsIconic(win)&&M("off"))RestorePointer();
 }
 return true;
 }
 static Point originalPointer,placedPointer;
 static bool moved;
 static void MovePointer(Point p){
 if(Stop()||GetForegroundWindow()!=win||!Own(p)||Stamp()!=stamp||Busy())throw new Shift("用户操作、窗口变化或游戏重启");
 if(!moved)originalPointer=Cursor.Position;
 else if(Cursor.Position!=placedPointer)throw new Shift("鼠标位置变化");
 placedPointer=p;moved=true;
 if(Cursor.Position!=p){Cursor.Position=p;stamp=Stamp();}
 }
 static void RestorePointer(){
 if(!moved)return;
 moved=false;
 if(!Stop()&&!Busy()&&Stamp()==stamp&&Cursor.Position==placedPointer&&GetForegroundWindow()==win&&Own(placedPointer)){
 Cursor.Position=originalPointer;stamp=Stamp();
 Log("本轮结束 · 鼠标归位，未点击");
 }
 }
 static uint stamp;
 static void Locate(){
 origin=Point.Empty;
 Check(GetClientRect(win,out r)&&ClientToScreen(win,ref origin),"找不到 NN");
 w=r.right;h=r.bottom;
 Check(w>=800&&h>=600,"NN 窗口过小，请放大");
 Guard();
 }

 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
 static void Fit(){
 RECT z;
 if(IsZoomed(win)||!GetWindowRect(win,out z)||Id(win)!=owner||!Quiet())return;
 Rectangle area=Screen.FromHandle(win).WorkingArea;
 int width=Math.Min(z.right-z.x,area.Width),height=Math.Min(z.bottom-z.y,area.Height);
 int left=Math.Max(area.Left,Math.Min(z.x,area.Right-width));
 int top=Math.Max(area.Top,Math.Min(z.y,area.Bottom-height));
 if(left==z.x&&top==z.y&&width==z.right-z.x&&height==z.bottom-z.y)return;
 if(SetWindowPos(win,IntPtr.Zero,left,top,width,height,20)){
 Log("将越界窗口移回工作区 "+width+"x"+height);Thread.Sleep(300);
 }
 }
 static void Complete(){
 outcome=pausedByUs?"已发送暂停且界面确认":"界面已暂停，本轮未发送暂停";
 inRound=false;
 if(pausedByUs&&!manualRound){
 countAuto++;
 lastResult=DateTime.Now.ToString("MM-dd HH:mm")+"  已自动暂停";
 try{File.AppendAllText("confirmed.log",DateTime.Now.ToString("s")+Environment.NewLine);}catch(Exception e){Log("保存统计失败 · "+ErrorText(e));}
 if(successNotice)pendingTip="绝地求生已退出，NN 已显示「开启时长」。";
 }
 Log(pausedByUs?"暂停已确认":"时长已经暂停，无需操作");
 if(originalMini&&Id(win)==owner&&!GameBlocksInput()&&!Busy()&&Stamp()==stamp&&GetForegroundWindow()==win)Note("重新最小化请求已提交="+ShowWindowAsync(win,7));
 }
 static bool Attempt(){
 moved=false;
 try{return AttemptCore();}
 finally{RestorePointer();}
 }
 static bool AttemptCore(){
 if(!WaitIdle())return false;
 stamp=Stamp();
 if(IsIconic(win)){
 Note("请求恢复最小化窗口");
 ShowWindowAsync(win,9);
 for(int i=0;i<30&&IsIconic(win);i++){Thread.Sleep(100);if(Stop())return false;}
 Thread.Sleep(350);
 }
 if(!IsWindowVisible(win)||IsIconic(win)||Stop()){Note("未进入识别 · 可见="+IsWindowVisible(win)+" · 最小化="+IsIconic(win));return false;}
 if(Busy())throw new Shift("按键或设置窗口正在使用");
 if(Stamp()!=stamp)throw new Shift("系统输入时间变化");
 Fit();
 if(Stop()||Busy()||Stamp()!=stamp)return false;
 SetForegroundWindow(win);Thread.Sleep(350);
 if(GetForegroundWindow()!=win)throw new Shift("NN 未获得前台，稍后重试");
 var tries=new System.Collections.Generic.Dictionary<string,int>();
 string last="";
 Stopwatch since=Stopwatch.StartNew();
 for(int i=0;i<25;i++){
 Thread.Sleep(280);Deadline();
 if(Stop())return false;
 if(Busy())throw new Shift("按键或设置窗口正在使用");
 if(Stamp()!=stamp)throw new Shift("系统输入时间变化");
 Locate();if(i==0||i==8)Calibrate();
 string a=State();
 lastScene=a;
 if(last!=a||i==24)Note(a+" · "+View()+" · "+blockReason);
 if(last!=a){Log(a+" · "+w+"×"+h+" · "+S(100)+"%");last=a;}
 if(a=="等待时长明细收起"&&i<5){
 Point away=At(S(180),S(120));
 if(Own(away)&&Stamp()==stamp&&!Busy()&&!Stop()){
 MovePointer(away);Thread.Sleep(440);
 }
 continue;
 }
 if(a=="已完成"){Thread.Sleep(400);if(State()==a){RestorePointer();if(Stop())return false;Complete();return true;}continue;}
 if(a=="部分区域被遮挡")throw new Shift("识别区域被遮挡，稍后重试");
 int x=0,y=0;
 switch(a){
 case "结束游戏":x=152;y=h-83;break;
 case "结束列表加速":x=279;y=361;break;
 case "停止加速并结束游戏 · 继续":x=w/2-103;y=h/2+66;break;
 case "继续":x=w/2-92;y=h/2+66;break;
 case "展开管理":x=328;y=h-83;break;
 case "暂停时长":x=290;y=264;break;
 case "确定暂停":x=w/2-92;y=h/2+134;break;
 default:continue;
 }
 int n;tries.TryGetValue(a,out n);
 if(n>=2||(n>0&&since.ElapsedMilliseconds<(a=="暂停时长"?3500:1800)))continue;
 if(a=="暂停时长"&&n>0)continue;
 tries[a]=n+1;since.Restart();
 if(a=="暂停时长")Log("暂停复核 · 本轮仅尝试一次");
 if(Click(a,x,y)){
 if(a=="结束游戏"||a=="结束列表加速")sentEnd=true;
 if(a=="暂停时长")pausedByUs=true;
 tries[a]=n+1;since.Restart();Thread.Sleep(350);
 }else if(a=="暂停时长"){since.Restart();}
 }
 return false;
 }
 static void ProcessExit(bool manual){
 manualRound=manual;pausedByUs=false;sentEnd=false;originalMini=IsIconic(win);
 remindAt=LimitMs;finishAt=Math.Max(300000,remindAt)+12000;
 cancellation=new Cancellation();
 try{
 round.Restart();reminder=false;inRound=true;BeginReport();
 Log(manual?"手动暂停 · 等待空闲":"已退游 · 预留 15 秒重新连接");
 var times=new System.Collections.Generic.SortedSet<int>();
 times.Add(manual?0:15000);times.Add(30000);times.Add(remindAt);times.Add(120000);times.Add(Math.Max(300000,remindAt));
 int previous=-20000;
 foreach(int due in times){
 if(due<previous+10000){Note("略过相距过近的重试点 "+due+"ms");continue;}
 Note("下一检查点 · 退游后 "+due/1000+" 秒");
 while(round.ElapsedMilliseconds<due){if(Stop()){Log("本轮已取消，等待下次游戏");return;}Thread.Sleep(100);}
 if(Stop())return;
 try{
 if(!WaitIdle())return;
 attemptNumber++;Note("进入本轮操作 · 最小化="+IsIconic(win));
 previous=(int)round.ElapsedMilliseconds;
 if(Attempt())return;
 Note("本轮未确认 · "+lastScene);
 }catch(Shift ex){lastStop=ex.Message;Log("已让出控制 · "+ex.Message);previous=-20000;}
 catch(TimeoutException){lastStop="超过本次处理时限";break;}
 catch(Exception ex){lastStop=ErrorText(ex);Log("稍后重试 · "+lastStop);}
 if(Stop())return;
 }
 Log("本次未确认暂停，请手动检查");
 }catch(TimeoutException){lastStop="等待空闲超时";Log("超时，请手动检查时长");}
 finally{inRound=false;cancellation=null;EndReport();working=false;reminder=false;}
 }
 static void RescueNotice(){
 // Read visible controls only. No activation, mouse movement or clicks.
 bool knownOff=false;
 if(!IsIconic(win)&&GetForegroundWindow()==win){
 try{Locate();knownOff=M("panel")&&M("off");}catch{}
 }
 if(!knownOff&&!GameBlocksInput()){
 pendingTip="连接 NN 已满 3 分钟，还没玩吃鸡。请看一眼时长是否还在扣，本次不会自动暂停。";
 Log("已提醒检查余额");
 }
 }
 static void Alert(string message){
 Log(message);
 Thread t=new Thread(new ThreadStart(delegate(){
 MessageBox.Show(message,"NN 退游助手 · 请手动检查",MessageBoxButtons.OK,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button1,MessageBoxOptions.DefaultDesktopOnly);
 }));
 t.IsBackground=true;t.Start();
 }
 // Only geometry and green-channel thresholds. Pixel masks stay local.
 const string TemplateLayout=@"logo 74 14 94 22 135
tab 316 1306 24 22 120
bottom 96 1305 120 24 150
panel 25 170 73 18 150
pause 253 251 74 26 165
off 253 251 74 26 130
title 606 718 68 22 150
warning 468 752 344 16 200
ok 524 822 48 24 130
pubg 90 339 73 21 150
start 234 348 92 26 130
home 83 186 110 22 145
box 460 545 85 23 150
end 234 348 92 26 165
dlgHead 461 363 81 23 150
dlgText 461 431 314 20 150
dlgGo 528 505 40 21 130
plain 108 805 96 24 155
idleTab 315 806 26 22 135
idleBottom 96 805 119 24 130
dlgWideHead 440 363 182 23 150
dlgWideText 440 430 393 22 150
dlgWideGo 517 505 42 22 130";
 static void LoadTemplates(string path){
 using(FileStream input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
 Check(input.Length<=131072,"模板文件过大");
 using(StreamReader reader=new StreamReader(input)){
 ValidateTemplates(reader.ReadToEnd());
 }
 }
 }
 static void ValidateTemplates(string data){
 var expected=new System.Collections.Generic.Dictionary<string,string>();
 foreach(string row in TemplateLayout.Replace("\r","").Split('\n'))expected.Add(row.Split(' ')[0],row);
 var next=new System.Collections.Generic.Dictionary<string,string[]>();
 using(StringReader reader=new StringReader(data)){
 string row;
 while((row=reader.ReadLine())!=null){
 string[] parts=row.Split(' ');
 string key=parts[0], spec;
 if(parts.Length!=7||!expected.TryGetValue(key,out spec)||!row.StartsWith(spec+" ",StringComparison.Ordinal)||next.ContainsKey(key))
 throw new InvalidDataException("模板名称、位置或尺寸异常");
 int size=int.Parse(parts[3])*int.Parse(parts[4]);
 Check(parts[6].Length==size,"模板长度异常 "+key);
 int ink=0;
 foreach(char c in parts[6]){
 if(c=='1')ink++;
 else Check(c=='0',"模板字符异常 "+key);
 }
 Check(ink*100>=size*5&&ink*100<=size*95,"模板对比不足 "+key);
 next.Add(key,parts);
 }
 }
 Check(next.Count==expected.Count,"模板不完整");
 Check(next["pause"][6]!=next["off"][6]&&next["end"][6]!=next["start"][6],"冲突状态使用了相同模板");
 shapes=next;
 }
 static void TestPrivacy(){
 const string marker="SYNTHETIC_PRIVATE_MARKER";
 string payload=@"C:\Example\"+marker+Environment.NewLine+"已完成";
 Check(!ErrorText(new IOException(payload)).Contains(marker),"异常文本泄漏");
 Check(SummaryForExport()=="","未操作时不应导出");
 status=nnVersion=lastScene=lastStop=writeFault=outcome=casePath=payload;
 context.Enqueue(payload);
 attemptNumber=2;clickCount=3;pauseCount=1;
 lastSummary=BuildSummary();
 string summary=SummaryForExport();
 Check(!summary.Contains(marker)&&summary.Contains("未确认")&&summary.Contains("其他或未识别"),"摘要包含非白名单数据");
 Check(summary.Contains("尝试轮数：2，发出点击：3，其中暂停：1"),"缺少操作计数");
 caseId=payload;Check(SummaryForExport()=="","不得导出上一轮摘要");caseId="";
 working=true;Check(SummaryForExport()=="","操作中不应导出");working=false;
 inRound=true;Check(SummaryForExport()=="","处理中不应导出");inRound=false;
 Check(PublicResult("已取消 · 游戏重新启动")=="重连取消"&&PublicScene("部分区域被遮挡")=="有遮挡","诊断分类错误");
 Check(PublicResult("已发送暂停且界面确认"+payload)=="未确认","不接受附加文本");
 lastSummary=casePath=lastScene=lastStop=status=nnVersion=writeFault=outcome="";
 context.Clear();attemptNumber=clickCount=pauseCount=0;
 }
 static void TestSessions(){
 GameState absent=ClassifyGames(7,0,i=>7),local=ClassifyGames(7,2,i=>7);
 GameState foreign=ClassifyGames(7,1,i=>9);
 Check(absent==GameState.Absent&&local==GameState.Here,"本会话识别失败");
 Check(foreign==GameState.Blocked&&ClassifyGames(7,2,i=>i==0?7:9)==GameState.Blocked,"跨会话未拦截");
 GameState unknown=ClassifyGames(7,2,delegate(int i){
 if(i==1)throw new InvalidOperationException();
 return 7;
 });
 Check(unknown==GameState.Blocked,"进程查询失败不能判为退游");
 var detector=new ExitDetector();
 Check(!detector.Sample(foreign)&&!detector.Sample(absent),"其他会话退游不应触发");
 Check(!detector.Sample(local)&&!detector.Sample(unknown)&&!detector.Sample(absent),"查询中断后应取消");
 Check(!detector.Sample(local)&&!detector.Sample(foreign)&&!detector.Sample(absent),"混合会话应解除等待");
 Check(!detector.Sample(local)&&detector.Sample(absent)&&!detector.Sample(absent),"恢复后只应触发一次");
 var attempt=new Cancellation();
 Check(attempt.Observe(unknown,false,true)&&attempt.Observe(absent,false,true)
 &&PublicResult("已取消 · "+attempt.Reason)=="游戏会话不明取消","会话异常必须取消后续重试");
 }
 static void TestSafety(){
 TestSessions();
 var oldSlot=new ManualSlot();
 var freshSlot=new ManualSlot();
 Check(oldSlot.Queue(oldSlot,100)&&!oldSlot.Queue(oldSlot,110),"同一请求应去重");
 Check(!freshSlot.Take(120),"重连后不应继承旧窗口请求");
 Check(!oldSlot.Queue(freshSlot,130)&&!freshSlot.Queue(null,130),"过期菜单或游戏中不能补停");
 Check(freshSlot.Queue(freshSlot,200)&&!freshSlot.Take(2200)&&!freshSlot.Take(2201),"超时请求应丢弃");
 Check(freshSlot.Queue(freshSlot,int.MaxValue-100)&&freshSlot.Take(int.MinValue+250)
       &&!freshSlot.Take(int.MinValue+251),"跨计时器回绕只能领取一次");
 Check(!freshSlot.Queue(oldSlot,2400),"旧菜单不可向新连接排队");

 for(int i=0;i<3;i++){
 var current=new Cancellation();
 Check(!current.Observe(GameState.Absent,false,true),"正常状态不应取消");
 Check(current.Observe(i==0?GameState.Here:GameState.Absent,i==1,i!=2),"重连、Esc 或更换窗口应取消");
 string first=current.Reason;
 Check(current.Observe(GameState.Absent,false,true)&&current.Observe(GameState.Here,true,false)&&current.Reason==first,"重试时丢失首次取消原因");
 }
 Check(!new Cancellation().Observe(GameState.Absent,false,true),"新一轮应独立");
 Point start=new Point(-110,20);
 foreach(Point blockedPoint in new Point[]{new Point(-110,20),new Point(-37,20),new Point(-110,45),new Point(-37,45),
 new Point(-73,20),new Point(-73,45),new Point(-110,33),new Point(-37,33),new Point(-73,33)}){
 Check(!AreaClear(start,74,26,delegate(Point p){return p!=blockedPoint;}),"遮挡漏检");
 }
 Check(AreaClear(start,74,26,delegate(Point p){return new Rectangle(start,new Size(74,26)).Contains(p);}),"采样越界");
 Check(!AreaClear(start,0,26,delegate(Point p){return true;}),"空区域不应通过");
 }
 static void TestTemplates(){
 var fixture=new System.Text.StringBuilder();
 foreach(string line in TemplateLayout.Replace("\r","").Split('\n')){
 string[] fields=line.Split(' ');
 int count=int.Parse(fields[3])*int.Parse(fields[4]);
 fixture.Append(line).Append(' ');
 int phase=fields[0]=="pause"||fields[0]=="start"?1:0;
 for(int i=0;i<count;i++)fixture.Append((i+phase)%2==0?'1':'0');
 fixture.AppendLine();
 }
 string good=fixture.ToString();
 ValidateTemplates(good);
 var valid=shapes;
 string first=good.Substring(0,good.IndexOf('\n')+1);
 foreach(string bad in new string[]{good.Substring(first.Length),good+first,good.Replace("logo 74 ","logo 75 "),
 good.Replace("1010","101x"),good.Replace("1010","0000"),good.Replace("idleTab ","unknown "),
 good.Replace(valid["pause"][6],valid["off"][6])}){
 bool rejected=false;
 try{ValidateTemplates(bad);}catch(Exception){rejected=true;}
 Check(rejected&&Object.ReferenceEquals(valid,shapes),"损坏模板未被安全拒绝");
 }
 shapes.Clear();
 }
 static void Run(){
 for(;;){
 manualSlot=null;Log("1.0.3 · 等待连接 NN 绝地求生主页");
 Stopwatch bindTimer=Stopwatch.StartNew();
 for(;;){
 Thread.Sleep(400);
 try{
 win=GetForegroundWindow();if(win==IntPtr.Zero)continue;
 owner=Id(win);
 using(Process proc=Process.GetProcessById(owner)){
 if(!String.Equals(proc.ProcessName,"nn",StringComparison.OrdinalIgnoreCase)||!String.Equals(proc.MainModule.FileName,client,StringComparison.OrdinalIgnoreCase))continue;
 }
 Locate();Calibrate();
 if(M("home")||M("panel")||M("logo")||M("dlgWideHead")||M("dlgHead")||M("title"))break;
 if(bindTimer.ElapsedMilliseconds>30000){Note("未找到可识别的 NN 主页 · "+w+"×"+h);bindTimer.Restart();}
 }catch(Exception ex){if(bindTimer.ElapsedMilliseconds>30000){Note("尝试连接异常 · "+ex.GetType().Name);bindTimer.Restart();}continue;}
 }
 try{nnVersion=FileVersionInfo.GetVersionInfo(client).FileVersion;}catch{nnVersion="未获取";}
 Note(Info());Log("已连接 NN · 等待启动 PUBG");
 var detector=new ExitDetector();bool checkedOnce=false;
 Stopwatch session=Stopwatch.StartNew();
 for(;;){
 Thread.Sleep(350);
 if(Id(win)!=owner){manualSlot=null;Log("NN 已关闭，等待重新连接");break;}
 GameState game=ReadGames(),prior=detector.Previous;
 bool armed=detector.Sample(game);
 if(game!=GameState.Absent){
 manualSlot=null;checkedOnce=true;
 if(prior!=game)Log(game==GameState.Here?"游戏中 · 等待退出":"游戏会话不明或有其他会话 · 请手动检查");
 continue;
 }
 if(prior==GameState.Blocked)Log("等待本会话启动 PUBG · 已跳过不确定的退游");
 // Only publish a fresh slot after observing an idle session. A pending
 // automatic exit must retain its full reconnect grace period.
 if(!armed&&manualSlot==null)manualSlot=new ManualSlot();
 bool manual=!armed&&manualSlot.Take(Environment.TickCount);
 if(!armed&&!manual){
 if(!checkedOnce&&session.ElapsedMilliseconds>=180000){checkedOnce=true;RescueNotice();}
 continue;
 }
 manualSlot=null;working=true;checkedOnce=true;
 ProcessExit(manual);
 }
 }
 }
 static volatile string status="等待连接 NN";
 static volatile int IdleMs=5000,LimitMs=60000;
 // A menu keeps the exact idle interval it opened in. Late UI callbacks can
 // only write into that old slot, never into a replacement connection.
 sealed class ManualSlot {
 internal const uint MaxAgeMs=2000;
 readonly object gate=new object();
 bool pending;
 int queued;
 internal bool Queue(ManualSlot active,int now){
 lock(gate){
 if(this!=active||pending)return false;
 queued=now;pending=true;return true;
 }
 }
 internal bool Take(int now){
 lock(gate){
 if(!pending)return false;
 pending=false;
 return unchecked((uint)(now-queued))<MaxAgeMs;
 }
 }
 }
 static volatile ManualSlot manualSlot;
 static volatile bool editing,working;
 static NotifyIcon tray;
 static Form options;
 static System.Windows.Forms.Timer heartbeat;
 static ToolStripMenuItem summary,manualItem;
 static string client;
 static readonly string homeDir=AppDomain.CurrentDomain.BaseDirectory;
 static void Preferences(){
 if(options!=null){options.Activate();return;}
 editing=true;
 try{
 using(Form f=new Form()){
 options=f;f.Text="退游助手 1.0.3  ·  个人版";f.Font=System.Drawing.SystemFonts.MessageBoxFont;
 f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
 f.ClientSize=new Size(560,398);f.BackColor=Color.White;f.FormBorderStyle=FormBorderStyle.FixedDialog;
 f.MaximizeBox=false;f.MinimizeBox=false;f.StartPosition=FormStartPosition.CenterScreen;
 f.Icon=tray.Icon;f.TopMost=true;
 string[] labels={"鼠标和键盘停用几秒后，帮我暂停加速时长？","退出游戏多久还没暂停，就提醒我手动关？"};
 string[] tips={"退游后先留 15 秒给你重连。你在用电脑时，助手会等你停下再操作。","从退出游戏开始计时。移动鼠标不会让提醒推迟。"};
 int[] current={IdleMs/1000,LimitMs/1000};
 int[] maxima={120,240};
 NumericUpDown[] fields=new NumericUpDown[2];
 CheckBox notify=new CheckBox{Left=24,Top=242,Width=490,Height=28,Text="自动暂停成功后，在桌面右下角通知我",Checked=successNotice};
 f.Controls.Add(notify);
 f.Controls.Add(new Label{Text="暂停失败时一定提醒。打开 NN 后 3 分钟没玩吃鸡，只提醒你检查余额。",Left=24,Top=282,Width=510,Height=50,ForeColor=Color.DimGray});
 f.Controls.Add(new Label{Text="什么时候自动暂停加速时长？",Font=new Font("Microsoft YaHei UI",13,FontStyle.Bold),Left=22,Top=16,Width=500,Height=35});
 for(int i=0;i<2;i++){
 int y=65+88*i;
 f.Controls.Add(new Label{Text=labels[i],Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold),Left=24,Top=y,Width=408,Height=27});
 fields[i]=new NumericUpDown{Left=434,Top=y-2,Width=72,Minimum=i==0?1:25,Maximum=maxima[i],Value=current[i],Font=new Font("Microsoft YaHei UI",10)};
 f.Controls.Add(fields[i]);f.Controls.Add(new Label{Text="秒",Left=513,Top=y+2,Width=36});
 Label tip=new Label{Left=24,Top=y+32,Width=516,Height=45,ForeColor=Color.FromArgb(71,85,105)};
 int index=i;
 EventHandler refresh=delegate{
 int seconds=(int)fields[index].Value;
 string time=seconds>=60?(seconds/60)+" 分钟"+(seconds%60==0?"":" "+(seconds%60)+" 秒"):seconds+" 秒";
 tip.Text=time+"  ·  "+tips[index];
 };
 fields[i].ValueChanged+=refresh;refresh(null,EventArgs.Empty);f.Controls.Add(tip);
 }
 Button defaults=new Button{Text="恢复默认",Left=24,Top=343,Width=96,Height=35};
 Button cancel=new Button{Text="取消",Left=350,Top=343,Width=85,Height=35,DialogResult=DialogResult.Cancel};
 Button save=new Button{Text="保存",Left=446,Top=343,Width=90,Height=35,BackColor=Color.RoyalBlue,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
 defaults.Click+=delegate{fields[0].Value=5;fields[1].Value=60;notify.Checked=true;};
 save.Click+=delegate{
 int a=(int)fields[0].Value,b=(int)fields[1].Value;
 if(b<a+10){MessageBox.Show(f,"第二项至少要填 "+(a+10)+" 秒，给助手留出 10 秒操作时间。");return;}
 try{
 File.WriteAllLines("times.ini",new string[]{a.ToString(),b.ToString(),notify.Checked.ToString()});
 IdleMs=a*1000;LimitMs=b*1000;successNotice=notify.Checked;Note("设置已保存 · "+Info());f.Close();
 }catch(Exception ex){MessageBox.Show(f,ex.Message);}
 };
 f.Controls.AddRange(new Control[]{defaults,cancel,save});f.AcceptButton=save;f.CancelButton=cancel;f.ShowDialog();
 }
 }finally{options=null;editing=false;}
 }
 static void LoadPrefs(){
 try{
 string[] lines=File.ReadAllLines("times.ini");
 int a=int.Parse(lines[0]),b=int.Parse(lines[1]);
 if(a>=1&&a<=120&&b>=a+10){IdleMs=a*1000;LimitMs=Math.Max(25,Math.Min(240,b))*1000;}
 successNotice=lines.Length<3||lines[2]!="False";
 }catch(Exception){}
 try{foreach(string line in File.ReadLines("confirmed.log")){DateTime dt;if(DateTime.TryParse(line,out dt)){countAuto++;lastResult=dt.ToString("MM-dd HH:mm")+"  已自动暂停";}}}catch{}
 }
 static bool Running(){
 bool found=false;
 foreach(Process p in Process.GetProcessesByName("nn")){
 using(p){try{if(p.SessionId==sessionId)found=true;}catch{}}
 }
 return found;
 }
 static int sessionId=Process.GetCurrentProcess().SessionId;
 static string FindClient(){
 string path=File.Exists("client.txt")?File.ReadAllText("client.txt").Trim():"";
 if(File.Exists(path)&&String.Equals(Path.GetFileName(path),"nn.exe",StringComparison.OrdinalIgnoreCase))return path;
 foreach(Process p in Process.GetProcessesByName("nn")){
 using(p){try{if(p.SessionId==sessionId&&p.MainWindowHandle!=IntPtr.Zero)path=p.MainModule.FileName;}catch{}}
 }
 if(!File.Exists(path)||!String.Equals(Path.GetFileName(path),"nn.exe",StringComparison.OrdinalIgnoreCase)){
 using(OpenFileDialog pick=new OpenFileDialog()){
 pick.Title="首次设置：请选择 NN 客户端 nn.exe（也可选原 NN 快捷方式）";
 pick.Filter="NN 客户端|nn.exe;*.lnk|应用程序|*.exe";pick.DereferenceLinks=true;pick.RestoreDirectory=true;
 pick.InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 if(pick.ShowDialog()!=DialogResult.OK)return null;
 path=pick.FileName;
 }}
 Check(String.Equals(Path.GetFileName(path),"nn.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(path),"未找到 nn.exe。请先正常打开 NN，再双击新快捷方式。");
 if(MessageBox.Show("请确认这是你的 NN 客户端。以后将从此路径启动。\r\n\r\n"+path,"首次连接",MessageBoxButtons.OKCancel)!=DialogResult.OK)return null;
 File.WriteAllText("client.txt",path);return path;
 }
 static void Launch(){
 Process.Start(new ProcessStartInfo(client){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(client)});
 }
 static void Quit(){
 editing=true;
 if(tray!=null)tray.Visible=false;
 if(options!=null)options.Close();
 Application.Exit();
 }
 static void Monitor(){
 try{Run();}catch(Exception ex){manualSlot=null;Log("监测异常 · "+ErrorText(ex));Alert("监测已停止，请检查时长并重启助手。"+ErrorText(ex));}
 }
 static void Shell(){
 LoadPrefs();
 Log("启动 · NN 退游助手 v1.0.3");Note(Info());
 ContextMenuStrip menu=new ContextMenuStrip();
 summary=new ToolStripMenuItem(status);summary.Enabled=false;
 menu.Items.Add(new ToolStripMenuItem("NN 退游助手  v1.0.3"){Enabled=false});
 menu.Items.Add(summary);
 ToolStripMenuItem total=new ToolStripMenuItem("自动暂停次数"){Enabled=false};
 ToolStripMenuItem latest=new ToolStripMenuItem(lastResult){Enabled=false};
 menu.Items.Add(total);menu.Items.Add(latest);menu.Items.Add(new ToolStripSeparator());
 menu.Items.Add("时间设置…",null,delegate{Preferences();});
 manualItem=new ToolStripMenuItem("现在就帮我暂停加速时长");
 ManualSlot menuSlot=null;
 menu.Opening+=delegate{
 menuSlot=manualSlot;
 manualItem.Enabled=menuSlot!=null&&!GameBlocksInput();
 };
 manualItem.Click+=delegate{
 if(menuSlot==null||GameBlocksInput()||!menuSlot.Queue(manualSlot,Environment.TickCount)){tray.ShowBalloonTip(2500,"暂时不能补停","请确认已连接 NN、游戏已退出且助手空闲。",ToolTipIcon.Info);return;}
 manualItem.Enabled=false;
 };
 menu.Items.Add(manualItem);
 ToolStripMenuItem diag=new ToolStripMenuItem("故障诊断");menu.Items.Add(diag);
 diag.DropDownItems.Add("预览并保存本次启动的最近摘要…",null,delegate{Export();});
 diag.DropDownItems.Add("本机详细记录（请勿公开）",null,delegate{try{Directory.CreateDirectory("Reports");Process.Start("explorer.exe","\""+Path.Combine(homeDir,"Reports")+"\"");}catch(Exception exc){MessageBox.Show(ErrorText(exc));}});
 diag.DropDownItems.Add(new ToolStripSeparator());
 diag.DropDownItems.Add("查看安装与清理结果",null,delegate{if(File.Exists("upgrade.txt"))Process.Start("notepad.exe","\""+Path.Combine(homeDir,"upgrade.txt")+"\"");});diag.DropDownItems.Add("查看运行日志",null,delegate{if(File.Exists("status.log"))Process.Start("notepad.exe","\""+Path.Combine(homeDir,"status.log")+"\"");});
 menu.Items.Add(new ToolStripSeparator());
 menu.Items.Add("只退出助手，不关闭 NN",null,delegate{Quit();});
 tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),ContextMenuStrip=menu,Text="NN 退游助手",Visible=true};
 tray.DoubleClick+=delegate{Preferences();};
 
 heartbeat=new System.Windows.Forms.Timer{Interval=500};
 heartbeat.Tick+=delegate{
 string label=writeFault==""?status:writeFault;
 summary.Text=label.Length>34?label.Substring(0,34)+"…":label;
 tray.Text="退游助手 1.0.3 · "+(label.Length>45?label.Substring(0,45):label);
 if(menu.Visible&&(menuSlot!=manualSlot||GameBlocksInput()))manualItem.Enabled=false;
 total.Text="累计自动暂停 "+countAuto+" 次";latest.Text=lastResult;
 string tip=Interlocked.Exchange(ref pendingTip,null);
 if(tip!=null)tray.ShowBalloonTip(3500,"退游助手",tip,ToolTipIcon.Info);
 if(inRound&&!reminder&&round.ElapsedMilliseconds>=remindAt&&!GameBlocksInput()){
 reminder=true;
 Alert("还没确认时长已经暂停。请检查 NN，若仍有红色「暂停时长」，请手动点击。助手会在空闲时继续检查。");
 }
 };
 heartbeat.Start();
 File.WriteAllText("running-103.txt","1.0.3");
 Thread monitor=new Thread(new ThreadStart(Monitor));monitor.IsBackground=true;monitor.Start();
 try{Application.Run();}finally{heartbeat.Stop();tray.Visible=false;tray.Dispose();menu.Dispose();}
 }
 [STAThread] static void Main(string[] args){
 if(args.Length!=0&&args[0]=="--offline"){
 try{
 TestPrivacy();
 TestSafety();
 TestTemplates();
 var bits=new System.Text.StringBuilder();
 for(int y=0;y<26;y++)for(int x=0;x<74;x++)
 bits.Append(y>=6&&y<20&&((x>=28&&x<34)||(x>=40&&x<46))?'1':'0');
 shapes.Add("pause",new string[]{"pause","0","0","74","26","150",bits.ToString()});
 TestButton();
 Console.WriteLine("PASS: session isolation, manual request isolation, diagnostic privacy, cancellation, window coverage, templates and pause pixels");
 }catch(Exception err){Console.Error.WriteLine(err);Environment.ExitCode=1;}
 return;
 }
 SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 try{
 Directory.SetCurrentDirectory(homeDir);
 if(args.Length!=0&&args[0]=="--test"){
 SelfTest();
 File.WriteAllText("selftest-103.txt","1.0.3");
 return;
 }
 if(!File.Exists("shapes.txt")){MessageBox.Show("缺少本机识别模板。助手不会启动 NN 或点击。");return;}
 LoadTemplates("shapes.txt");
 bool upgrade=args.Length>0&&args[0]=="--upgrade";
 bool first;using(Mutex m=new Mutex(true,"Local\\NNPause01",out first)){
 if(!first&&upgrade){MessageBox.Show("旧助手仍在运行。请退出所有蓝色暂停图标或旧版黑窗，再打开桌面联合入口。","1.0.3 尚未运行");return;}
 client=FindClient();if(client==null)return;
 if(!first){Launch();return;}
 if(!Running())Launch();
 Shell();
 }
 }catch(Exception ex){if(args.Length!=0&&args[0]=="--test"){File.WriteAllText("test-error.txt",ex.ToString());Environment.ExitCode=1;}else MessageBox.Show(ex.Message,"NN 退游助手");}
 }
 static void SelfTest(){
 LoadTemplates("shapes.txt");
 string oldDir=Directory.GetCurrentDirectory();
 string probe=Path.Combine(oldDir,"logtest-"+Guid.NewGuid().ToString("N"));
 Directory.CreateDirectory(probe);
 try{
 Directory.SetCurrentDirectory(probe);
 round.Restart();BeginReport();Note("写入自检");EndReport();
 string[] samples=Cases();
 Check(samples.Length==1&&File.ReadAllText(samples[0]).Contains("写入自检")&&File.ReadAllText(samples[0]).Contains("结束 |"),"报告读写自检失败");
 }finally{Directory.SetCurrentDirectory(oldDir);Directory.Delete(probe,true);}
 TestButton();
 LoadPrefs();Check(IdleMs>=1000&&LimitMs>=25000,"时间设置");
 using(Icon icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)){Check(icon!=null,"托盘图标");}
 }
 static void TestButton(){
 using(Bitmap sample=new Bitmap(74,26)){
 string detail;
 for(int y=0;y<26;y++)for(int x=0;x<74;x++)
 sample.SetPixel(x,y,shapes["pause"][6][74*y+x]=='1'?Color.White:Color.FromArgb(200,45,50));
 Check(PausePixels(sample,out detail),"暂停按钮自检失败");
 using(Graphics g=Graphics.FromImage(sample))g.Clear(Color.Black);
 Check(!PausePixels(sample,out detail),"开启时长保护自检失败");
 using(Graphics g=Graphics.FromImage(sample))g.Clear(Color.Red);
 Check(!PausePixels(sample,out detail),"纯色误点保护自检失败");
 }
 }
}
