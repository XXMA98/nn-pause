using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Clients = System.Collections.Generic.HashSet<System.Tuple<int, long>>;

// This executable is built independently of Watch.cs and never reads templates.
internal sealed class ExitReminder
{
    internal enum Phase { Waiting, Playing, Grace, Notified, Unavailable }
    internal const long GraceMs = 15000;
    internal Phase Current { get; private set; }
    private long deadline;

    // Remember only NN processes seen alongside the game. A replacement
    // process must not inherit the countdown even if Windows reuses its PID.
    private readonly Clients continuous = new Clients();

    internal bool Sample(long now, Clients nn, bool game)
    {
        if (game && nn.Count > 0)
        {
            continuous.Clear();
            continuous.UnionWith(nn);
            Current = Phase.Playing;
            return false;
        }
        continuous.IntersectWith(nn);
        if (continuous.Count == 0)
            Current = Phase.Waiting;
        else if (Current == Phase.Playing)
        {
            deadline = now + GraceMs;
            Current = Phase.Grace;
        }
        else if (Current == Phase.Grace && now >= deadline)
        {
            Current = Phase.Notified;
            return true;
        }
        return false;
    }

    internal void Invalidate()
    {
        // A failed process query is not evidence of a game exit.
        continuous.Clear();
        Current = Phase.Unavailable;
    }

    internal string Status(long now)
    {
        switch (Current)
        {
            case Phase.Playing: return "已检测到 NN 和 PUBG";
            case Phase.Grace: return "等待重连 · " + Math.Max(0L, (deadline - now + 999) / 1000) + " 秒";
            case Phase.Notified: return "已请求提醒 · 请手动核对时长";
            case Phase.Unavailable: return "进程检查失败 · 请手动核对时长";
            default: return "等待 NN 和 PUBG 同时运行";
        }
    }
}

internal sealed class ReminderTray : ApplicationContext
{
    private readonly NotifyIcon icon = new NotifyIcon();
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly ToolStripMenuItem status = new ToolStripMenuItem();
    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly ExitReminder reminder = new ExitReminder();
    private readonly int session;

    internal ReminderTray()
    {
        using (Process self = Process.GetCurrentProcess()) session = self.SessionId;
        status.Enabled = false;
        menu.Items.Add(status);
        menu.Items.Add("测试通知", null, delegate {
            icon.ShowBalloonTip(5000, "NN 退游提醒 · 测试", "这是一条测试通知，未操作客户端。", ToolTipIcon.Info);
        });
        menu.Items.Add("退出提醒", null, delegate { ExitThread(); });
        icon.Icon = SystemIcons.Information;
        icon.ContextMenuStrip = menu;
        icon.Visible = true;
        timer.Interval = 1000;
        timer.Tick += delegate { Poll(); };
        Poll();
        timer.Start();
    }

    private Clients CurrentClients()
    {
        var clients = new Clients();
        Process[] matches = Process.GetProcessesByName("nn");
        try
        {
            foreach (Process p in matches)
                if (p.SessionId == session)
                    clients.Add(Tuple.Create(p.Id, p.StartTime.ToUniversalTime().Ticks));
            return clients;
        }
        finally
        {
            foreach (Process p in matches) p.Dispose();
        }
    }

    private bool Running(string name)
    {
        Process[] matches = Process.GetProcessesByName(name);
        try
        {
            foreach (Process p in matches)
                if (p.SessionId == session) return true;
            return false;
        }
        finally
        {
            foreach (Process p in matches) p.Dispose();
        }
    }

    private void Poll()
    {
        bool notify = false;
        try
        {
            Clients nn = CurrentClients();
            bool game = nn.Count > 0 && Running("TslGame");
            notify = reminder.Sample(clock.ElapsedMilliseconds, nn, game);
        }
        catch (InvalidOperationException) { reminder.Invalidate(); }
        catch (System.ComponentModel.Win32Exception) { reminder.Invalidate(); }
        catch (UnauthorizedAccessException) { reminder.Invalidate(); }
        status.Text = reminder.Status(clock.ElapsedMilliseconds);
        icon.Text = "NN 退游提醒 · " + status.Text;
        if (notify)
            icon.ShowBalloonTip(10000, "PUBG 已退出", "NN 仍在运行，请手动检查是否需要暂停时长。", ToolTipIcon.Info);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Dispose();
            icon.Visible = false;
            icon.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class ReminderProgram
{
    private static void Require(bool ok, string test)
    {
        if (!ok) throw new Exception(test);
    }

    private static void Test()
    {
        var r = new ExitReminder();
        var none = new Clients();
        var nn = new Clients { Tuple.Create(7, 100L) };
        Require(!r.Sample(0, nn, false) && !r.Sample(30000, nn, false), "NN alone");
        Require(!r.Sample(31000, none, true) && !r.Sample(50000, nn, false), "no overlap");
        Require(!r.Sample(51000, nn, true) && !r.Sample(52000, nn, false), "arm");
        Require(r.Current == ExitReminder.Phase.Grace && r.Status(52000).Contains("15"), "countdown");
        Require(!r.Sample(66999, nn, false), "early notice");
        Require(!r.Sample(67000, nn, true), "reconnect wins at deadline");
        Require(!r.Sample(68000, nn, false) && !r.Sample(82999, nn, false), "fresh grace");
        Require(r.Sample(83000, nn, false) && !r.Sample(93000, nn, false), "once");
        Require(!r.Sample(94000, nn, true) && !r.Sample(95000, nn, false)
                && r.Sample(112000, nn, false), "new game and delayed tick");
        r.Sample(113000, nn, true);
        r.Sample(114000, nn, false);
        Require(!r.Sample(129000, none, false) && !r.Sample(131000, nn, false), "NN closed");
        r.Sample(132000, nn, true);
        r.Sample(133000, nn, false);
        r.Invalidate();
        Require(r.Current == ExitReminder.Phase.Unavailable && !r.Sample(150000, nn, false), "query failure");
        Require(!r.Sample(151000, nn, true) && !r.Sample(152000, nn, false)
                && r.Sample(167000, nn, false), "recovery");
    }

    private static void TestClientContinuity()
    {
        var r = new ExitReminder();
        var original = Tuple.Create(7, 100L);
        var helper = Tuple.Create(8, 200L);
        var first = new Clients { original };
        var both = new Clients { original, helper };
        var restarted = new Clients { Tuple.Create(7, 300L) };
        var other = new Clients { helper };

        r.Sample(0, first, true);
        Require(!r.Sample(1000, restarted, false) && r.Current == ExitReminder.Phase.Waiting,
                "NN replaced before first exit observation");
        r.Sample(2000, first, true);
        r.Sample(3000, first, false);
        Require(!r.Sample(18000, restarted, false) && r.Current == ExitReminder.Phase.Waiting,
                "PID reused at deadline");
        r.Sample(20000, first, true);
        r.Sample(21000, both, false);
        Require(!r.Sample(36000, other, false), "new helper cannot inherit grace");
        r.Sample(40000, both, true);
        r.Sample(41000, other, false);
        Require(r.Sample(56000, new Clients { Tuple.Create(8, 200L) }, false),
                "one original process survived");
        r.Sample(60000, first, true);
        r.Sample(61000, first, false);
        Require(!r.Sample(76000, restarted, true) && !r.Sample(77000, restarted, false)
                && r.Sample(92000, restarted, false), "new client and reconnect");
        r.Sample(93000, first, true);
        r.Invalidate();
        Require(!r.Sample(94000, first, false) && r.Current == ExitReminder.Phase.Waiting,
                "failed query drops the original processes");
    }

    [STAThread]
    internal static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--offline")
        {
            Test();
            TestClientContinuity();
            Console.WriteLine("PASS: reminder timing, reconnect, deduplication, NN restart, exit and recovery");
            return 0;
        }
        if (args.Length != 0) return 2;
        bool first;
        using (var single = new Mutex(false, @"Local\NNPauseReminder", out first))
        {
            if (!first)
            {
                MessageBox.Show("提醒已在运行，请查看任务栏通知区域。", "NN 退游提醒");
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var tray = new ReminderTray()) Application.Run(tray);
        }
        return 0;
    }
}
