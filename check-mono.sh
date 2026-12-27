#!/usr/bin/env bash
# Build the desktop source but run only the platform-independent self-tests.
set -eu
cd "$(dirname "$0")"
build="$(mktemp -d)"
trap 'rm -rf -- "$build"' EXIT
mcs -langversion:5 -r:System.Windows.Forms.dll -r:System.Drawing.dll \
    -out:"$build/Check.exe" Watch.cs
mono "$build/Check.exe" --offline
mcs -langversion:5 -r:System.Windows.Forms.dll -r:System.Drawing.dll \
    -out:"$build/Reminder.exe" Reminder.cs
mono "$build/Reminder.exe" --offline
