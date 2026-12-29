// Runs EditMode tests on Unity's bundled Mono, without the Editor. Built and started by fast.py.
// args: <test dll(s), ';' separated> <file with assembly search dirs> <editor-only list> <shard plan> <shard index> <shard count> [name filter, '|' separated]
// Prints "ASM <assembly> <passed> <failed> <engine>" per assembly, one line per test that did not pass ("FAIL|ENGINE <class> <method>: <message>"), "TIME <class> <s>" lines and a "RESULT" line.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Api;

internal static class Runner
{
    private sealed class Pick : ITestFilter
    {
        private readonly HashSet<string> skip; private readonly string[] want;
        private readonly Dictionary<string, int> plan; private readonly int shard, shards;
        public Pick(HashSet<string> skip, string[] want, Dictionary<string, int> plan, int shard, int shards) { this.skip = skip; this.want = want; this.plan = plan; this.shard = shard; this.shards = shards; }
        private int ShardOf(string name)
        {
            if (plan.TryGetValue(name, out var planned) && planned < shards) return planned;
            uint hash = 2166136261; foreach (var c in name) hash = (hash ^ c) * 16777619; return (int)(hash % (uint)shards);
        }
        public bool Pass(ITest test)
        {
            if (test.IsSuite)
            {
                foreach (var child in test.Tests) if (Pass(child)) return true;
                return false;
            }
            if (skip.Contains(test.ClassName) || skip.Contains(test.ClassName + "." + test.MethodName)) return false;
            if (ShardOf(test.ClassName) != shard) return false;
            if (want.Length == 0) return true;
            foreach (var w in want) if (test.FullName.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
        public bool IsExplicitMatch(ITest test) => false;
        public TNode ToXml(bool recursive) => new TNode("filter");
        public TNode AddToXml(TNode parent, bool recursive) => parent.AddElement("filter");
    }

    private sealed class Collect : ITestListener
    {
        public int Passed, Failed, Engine;
        private readonly TextWriter console = Console.Out;   // NUnit redirects Console.Out while a test runs
        public readonly Dictionary<string, double> Seconds = new Dictionary<string, double>();
        public void TestStarted(ITest test) { }
        public void TestOutput(TestOutput output) { }
        public void TestFinished(ITestResult r)
        {
            if (r.Test.IsSuite) return;
            Seconds.TryGetValue(r.Test.ClassName, out var total); Seconds[r.Test.ClassName] = total + r.Duration;
            if (r.ResultState.Status == TestStatus.Passed) { Passed++; return; }
            if (r.ResultState.Status != TestStatus.Failed) return;
            var message = ((r.Message ?? "") + " " + (r.StackTrace ?? "")).Replace('\n', ' ').Replace('\r', ' ');
            // Calls into the native engine cannot work here: that test belongs to the Editor run, it did not fail.
            bool engine = message.Contains("System.MissingMethodException :  assembly:<unknown assembly>") || message.Contains("(wrapper managed-to-native) UnityE") || message.Contains("No log scope is available") || message.Contains("ECall methods must be packaged");
            if (engine) Engine++; else Failed++;
            if (message.Length > 300) message = message.Substring(0, 300);
            console.WriteLine((engine ? "ENGINE " : "FAIL ") + r.Test.ClassName + " " + r.Test.MethodName + ": " + message);
        }
    }

    // Warm mode (`Runner.exe --serve`, started by the fast.py daemon): one request per stdin line, fields separated by TAB
    // (the Main arguments); every request runs in a fresh AppDomain so the tests see no leftover statics; the reply is the usual
    // output followed by a line "END". The process itself stays up, which saves Mono start-up and the runtime's own JIT.
    public sealed class Worker : MarshalByRefObject
    {
        public string Execute(string[] args)
        {
            var writer = new StringWriter();
            Console.SetOut(writer);
            Main(args);
            return writer.ToString();
        }
    }

    private static int Serve()
    {
        string line;
        var self = Assembly.GetExecutingAssembly().Location;
        while ((line = Console.In.ReadLine()) != null)
        {
            var domain = AppDomain.CreateDomain("run", null, new AppDomainSetup { ApplicationBase = Path.GetDirectoryName(self) });
            string reply;
            try
            {
                var worker = (Worker)domain.CreateInstanceFromAndUnwrap(self, "Runner+Worker");
                reply = worker.Execute(line.Split('\t'));
            }
            catch (Exception e) { reply = "CRASH " + e.GetType().Name + " " + e.Message.Replace('\n', ' ') + "\n"; }
            finally { AppDomain.Unload(domain); }
            Console.Out.Write(reply);
            Console.Out.WriteLine("END");
            Console.Out.Flush();
        }
        return 0;
    }

    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--serve") return Serve();
        var dirs = File.ReadAllLines(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
        {
            var name = new AssemblyName(e.Name).Name;
            foreach (var dir in dirs)
            {
                var path = Path.Combine(dir, name + ".dll");
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        return Run(args);
    }

    private static int Run(string[] args)
    {
        var skip = new HashSet<string>();
        if (File.Exists(args[2]))
            foreach (var line in File.ReadAllLines(args[2])) { var s = line.Split('#')[0].Trim(); if (s.Length > 0) skip.Add(s); }
        var want = args.Length > 6 && args[6].Length > 0 ? args[6].Split('|') : new string[0];
        var plan = new Dictionary<string, int>();
        foreach (var line in File.ReadAllLines(args[3])) { var parts = line.Split(' '); if (parts.Length == 2) plan[parts[0]] = int.Parse(parts[1]); }
        var collect = new Collect();
        var console = Console.Out;
        foreach (var dll in args[0].Split(';'))
        {
            int passed0 = collect.Passed, failed0 = collect.Failed, engine0 = collect.Engine;
            var assembly = Assembly.LoadFrom(Path.GetFullPath(dll));
            var runner = new NUnitTestAssemblyRunner(new DefaultTestAssemblyBuilder());
            var settings = new Dictionary<string, object> { { "NumberOfTestWorkers", 0 }, { "SynchronousEvents", true } };
            runner.Load(assembly, settings);
            runner.Run(collect, new Pick(skip, want, plan, int.Parse(args[4]), int.Parse(args[5])));
            Console.SetOut(console);
            console.WriteLine("ASM " + Path.GetFileNameWithoutExtension(dll) + " " + (collect.Passed - passed0) + " " + (collect.Failed - failed0) + " " + (collect.Engine - engine0));
        }
        foreach (var entry in collect.Seconds) console.WriteLine("TIME " + entry.Key + " " + entry.Value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        console.WriteLine("RESULT passed=" + collect.Passed + " failed=" + collect.Failed + " engine=" + collect.Engine);
        return 0;
    }
}
