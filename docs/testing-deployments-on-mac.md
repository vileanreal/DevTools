# Testing deployments on a Mac

Windows services and IIS app pools don't exist on macOS, so in Development DevTools can **simulate** them. This lets you
run real deployments and rollbacks (real packages, backups, file changes, history) and try slow stops/starts and Cancel.

## Turn it on

`src/DevTools.Web/appsettings.Development.json`:

```json
"Development": { "SimulateServices": true }
```

It only takes effect when all three are true: the Development environment (`dotnet run`), a non-Windows machine, and
this setting. A deployed server (Production on Windows) always controls the real services. On start-up the server log
shows: `Development:SimulateServices is on`.

## Control the behaviour with the name

Set a module's **App pool** or **Windows service** name (Manage modules) to:

| Name contains | Behaviour |
|---|---|
| `slow-stop-90` | takes 90 seconds to stop (any number of seconds) |
| `slow-start-60` | takes 60 seconds to start |
| `slow-30` | takes 30 seconds to stop and to start |
| `fail-stop` / `fail-start` | refuses to stop / start (an error) |
| `missing` | doesn't exist (the deployment is blocked before any change) |
| anything else | stops/starts in 2 seconds |

Every app pool and service starts as Running when the server starts. Like the real thing, a stop or start keeps going
after a deployment stops waiting for it.

## Things to try

1. **Long stop:** WebApi app pool `SampleApi-slow-stop-60`, deploy a package. The *Stop* step shows
   "waiting 1 min 05 s" and keeps going past 30 seconds.
2. **Cancel while stopping:** press **Cancel deployment** during that wait. Expect: *Patch files* never runs, files
   unchanged, the pool is started again (after it finishes stopping), the package is *Ready* again and the unused backup
   is deleted. History: *Deployment cancelled*.
3. **Cancel while starting:** Worker service `SampleWorker-slow-start-45`, deploy, press Cancel during *Start*. Expect:
   the new files stay, nothing is restored, the package is *Deployed* and can be rolled back.
4. **No cancel while patching:** the button is replaced by "Can't cancel while files are being replaced".
5. **Rollback** of a package whose service takes 45 seconds to start: it completes (the old 30-second limit is gone).
6. **Failures:** `fail-start` with auto-restore on → the files are restored from the backup.

The Sample App test system is in `scripts/create-deployment-demo.sh` (`--version-tests` for the version-check packages).
Clear the app pool / service names in Manage modules to go back to instant stops and starts.

## Not covered

The simulator replaces only `LocalSystemServiceRuntime` (ServiceController and `appcmd.exe`). How real IIS and Windows
services behave still needs a check on a Windows server — for example an app pool with a long *Shutdown Time Limit*.
