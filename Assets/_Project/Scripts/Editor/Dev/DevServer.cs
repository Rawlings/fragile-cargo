using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Resident dev server commands (the file protocol and Poll live in LookShots; Tools/dev.py is the client):
    ///   compile                    refresh, wait for compilation, reply ok|failed + error lines
    ///   test|Critical|all|REGEX    EditMode tests via TestRunnerApi (Critical = [Category("Critical")], like unity_test.py)
    ///   exec|Type.Method|args      run a static editor method (args in DevServer.ExecArgs)
    ///   tour|poses|expectedShots   Play Mode tour of the real game in this Editor (no player build); see StartTour
    /// Async commands reply later by writing done.txt. State that must survive a domain reload lives in SessionState.
    /// </summary>
    public static class DevServer
    {
        public static string ExecArgs = "";
        public static bool Busy => _testRun || SessionState.GetBool(KCompile, false) || SessionState.GetBool(KTour, false);

        private const string KCompile = "dev.compile", KCompileAt = "dev.compileAt", KTour = "dev.tour", KTourStart = "dev.tourStart",
            KTourExpected = "dev.tourExpected", KTourSaw = "dev.tourSaw", KTourLast = "dev.tourLast", KTourDir = "dev.tourDir", KPlayOpts = "dev.playopts";
        private static string _dir, _done;
        private static bool _testRun;
        private static readonly StringBuilder TestLog = new StringBuilder();
        private static int _pass, _fail, _skip;

        public static void Init(string dir, string doneFile)
        {
            _dir = dir; _done = doneFile;
            Directory.CreateDirectory(Path.Combine(dir, "compile"));
            CompilationPipeline.assemblyCompilationFinished -= OnAsm;
            CompilationPipeline.assemblyCompilationFinished += OnAsm;
        }

        // Errors per assembly survive the domain reload (and a later no-op refresh) as files; an assembly that compiles clean deletes its file.
        private static void OnAsm(string asm, CompilerMessage[] msgs)
        {
            string f = Path.Combine(_dir, "compile", Path.GetFileNameWithoutExtension(asm) + ".txt");
            var sb = new StringBuilder();
            foreach (CompilerMessage m in msgs)
                if (m.type == CompilerMessageType.Error) sb.AppendLine(m.message);
            if (sb.Length > 0) File.WriteAllText(f, sb.ToString()); else File.Delete(f);
        }

        private static void Reply(string text) { File.WriteAllText(_done, text); }

        public static bool TryHandle(string[] t)
        {
            switch (t[0])
            {
                case "compile":
                    AssetDatabase.Refresh();
                    SessionState.SetBool(KCompile, true);
                    SessionState.SetFloat(KCompileAt, (float)(EditorApplication.timeSinceStartup + 0.6));
                    return true;
                case "test": RunTests(t.Length > 1 ? t[1] : "Critical"); return true;
                case "exec": Exec(t.Length > 1 ? t[1] : "", t.Length > 2 ? t[2] : ""); return true;
                case "tour": StartTour(t.Length > 1 ? int.Parse(t[1]) : 20); return true;
            }
            return false;
        }

        /// <summary>Called every Editor tick (also after domain reload): completes the async commands.</summary>
        public static void Tick()
        {
            if (_dir == null) return;
            if (SessionState.GetBool(KCompile, false)
                && EditorApplication.timeSinceStartup >= SessionState.GetFloat(KCompileAt, 0f)
                && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                SessionState.SetBool(KCompile, false);
                var errs = new List<string>();
                foreach (string f in Directory.GetFiles(Path.Combine(_dir, "compile"), "*.txt")) errs.AddRange(File.ReadAllLines(f));
                Reply(errs.Count == 0 && !EditorUtility.scriptCompilationFailed ? "ok" : "failed\n" + string.Join("\n", errs.Distinct()));
            }
            if (SessionState.GetBool(KTour, false)) TourTick();
        }

        // ---- tests ----
        private sealed class TestCb : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor r)
            {
                if (r.HasChildren) return;
                if (r.TestStatus == TestStatus.Passed) _pass++;
                else if (r.TestStatus == TestStatus.Failed) { _fail++; TestLog.AppendLine("  FAIL  " + r.FullName + "\n        " + (r.Message ?? "").Trim().Replace("\n", "\n        ")); }
                else _skip++;
            }
            public void RunFinished(ITestResultAdaptor r)
            {
                _testRun = false;
                int total = _pass + _fail + _skip;
                string status = _fail == 0 && total > 0 ? "PASSED" : total == 0 ? "NO TESTS FOUND" : "FAILED";
                Reply((status == "PASSED" ? "ok" : "failed") + "\nTESTS (EditMode): " + status + "  total=" + total + " passed=" + _pass + " failed=" + _fail + " skipped=" + _skip + "\n" + TestLog);
            }
        }

        private static void RunTests(string what)
        {
            if (_testRun) { Reply("error tests already running"); return; }
            _pass = _fail = _skip = 0; TestLog.Clear(); _testRun = true;
            var f = new Filter { testMode = TestMode.EditMode };
            if (what == "Critical") f.categoryNames = new[] { "Critical" };
            else if (what != "all") f.groupNames = what.Split(';');
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new TestCb());
            api.Execute(new ExecutionSettings(f));
        }

        // ---- exec ----
        private static void Exec(string name, string args)
        {
            ExecArgs = args;
            int dot = name.LastIndexOf('.');
            string typeName = dot < 0 ? name : name.Substring(0, dot), method = dot < 0 ? "Run" : name.Substring(dot + 1);
            Type type = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } })
                .FirstOrDefault(x => x.FullName == typeName || x.Name == typeName);
            MethodInfo mi = type?.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (mi == null) { Reply("error no static parameterless method " + name); return; }
            var errors = new List<string>(); var logged = new List<string>();
            Application.LogCallback cb = (msg, st, ty) => { if (ty == LogType.Error || ty == LogType.Assert) logged.Add(msg.Split('\n')[0]); else if (ty == LogType.Exception) errors.Add(msg); };
            Application.logMessageReceived += cb;
            try { mi.Invoke(null, null); }
            catch (Exception e) { errors.Add((e.InnerException ?? e).ToString()); }
            finally { Application.logMessageReceived -= cb; }
            // Only an exception fails the command: the scene builders log benign LogErrors (FishNet prefab-hash noise) in batch runs too.
            Reply(errors.Count == 0 ? "ok" + (logged.Count > 0 ? "\n(" + logged.Count + " logged errors, e.g. " + logged[0] + ")" : "") : "failed\n" + string.Join("\n", errors.Take(20)));
        }

        // ---- play mode tour ----
        // The server is started with the tour options on its own command line (-host -port N -tour FILE -shots DIR; see dev.py), so the unmodified game reads them
        // through Environment.GetCommandLineArgs() exactly as in the player. Application.Quit() is a no-op in the Editor, so we finish when the expected PNG count
        // is reached (or no new PNG appears for 10 s) and leave Play Mode ourselves.
        private static void StartTour(int expected)
        {
            string shots = ArgOf("-shots");
            if (shots == null) { Reply("error server was not started with -shots (use dev.py --serve)"); return; }
            Directory.CreateDirectory(shots);
            foreach (string f in Directory.GetFiles(shots, "*.png")) File.Delete(f);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game_Amazon.unity");
            if (Environment.GetEnvironmentVariable("FC_DEVSRV_RELOAD") != "1")
            {
                // Skip the domain + scene reload on entering Play Mode (saves seconds). Only in this session: restored when the tour ends.
                SessionState.SetInt(KPlayOpts, (int)EditorSettings.enterPlayModeOptions);
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            }
            SessionState.SetBool(KTour, true); SessionState.SetBool(KTourSaw, false);
            SessionState.SetInt(KTourExpected, expected); SessionState.SetString(KTourDir, shots);
            SessionState.SetFloat(KTourStart, (float)EditorApplication.timeSinceStartup); SessionState.SetFloat(KTourLast, (float)EditorApplication.timeSinceStartup);
            SessionState.SetInt("dev.tourCount", 0);
            EditorApplication.isPlaying = true;
        }

        private static void TourTick()
        {
            double now = EditorApplication.timeSinceStartup;
            bool playing = EditorApplication.isPlaying;
            if (playing) SessionState.SetBool(KTourSaw, true);
            string dir = SessionState.GetString(KTourDir, "");
            int count = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.png").Length : 0;
            if (count != SessionState.GetInt("dev.tourCount", 0)) { SessionState.SetInt("dev.tourCount", count); SessionState.SetFloat(KTourLast, (float)now); }
            bool finished = count >= SessionState.GetInt(KTourExpected, 1) || (count > 0 && now - SessionState.GetFloat(KTourLast, 0f) > 10)
                || now - SessionState.GetFloat(KTourStart, 0f) > 100;
            if (playing && finished) { EditorApplication.isPlaying = false; return; }
            if (!playing && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(KTourSaw, false))
            {
                SessionState.SetBool(KTour, false);
                if (Environment.GetEnvironmentVariable("FC_DEVSRV_RELOAD") != "1")
                {
                    EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(KPlayOpts, 0);
                }
                Reply((count > 0 ? "ok " : "failed ") + count + " shots in " + (now - SessionState.GetFloat(KTourStart, 0f)).ToString("0.0") + "s");
            }
        }

        private static string ArgOf(string key)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == key) return a[i + 1];
            return null;
        }
    }
}
