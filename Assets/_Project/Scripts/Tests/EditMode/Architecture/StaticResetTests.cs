using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FragileCargo.Architecture.Tests
{
    /// <summary>
    /// Enter Play Mode with domain reload disabled keeps every static alive between sessions (stale event handlers, singletons,
    /// caches of destroyed Unity objects). Every runtime type with mutable statics must therefore own a
    /// <c>[RuntimeInitializeOnLoadMethod]</c> reset, or be marked <c>[AllowStatic("reason")]</c> in Core. Scans by reflection so new statics cannot slip in.
    /// </summary>
    public sealed class StaticResetTests
    {
        private const BindingFlags AllStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly HashSet<string> MutableCollections = new HashSet<string>
        {
            "List`1", "Dictionary`2", "HashSet`1", "Queue`1", "Stack`1", "EventChannel`1",
        };

        private static readonly string[] Modules = { "Core", "VehiclePhysics", "CargoSystem", "FieldBuilding", "Networking", "UI", "Game" };

        private static IEnumerable<Type> RuntimeTypes()
        {
            foreach (string m in Modules)
            {
                try { Assembly.Load("FragileCargo." + m); }
                catch (Exception) { /* not built in this run */ }
            }

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = asm.GetName().Name;
                if (!name.StartsWith("FragileCargo.", StringComparison.Ordinal) || name.EndsWith(".Tests", StringComparison.Ordinal) || name.Contains("EditorTools")) continue;
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (Type t in types)
                {
                    if (t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false) || t.IsGenericTypeDefinition) continue;
                    yield return t;
                }
            }
        }

        private static bool HasAllow(MemberInfo m) => m.GetCustomAttributes(false).Any(a => a.GetType().Name == "AllowStaticAttribute");

        private static bool AllowedByType(Type t)
        {
            for (Type c = t; c != null; c = c.DeclaringType) if (HasAllow(c)) return true;
            return false;
        }

        private static bool HasReset(Type t)
        {
            for (Type c = t; c != null; c = c.DeclaringType)
                foreach (MethodInfo m in c.GetMethods(AllStatic))
                    if (m.IsDefined(typeof(RuntimeInitializeOnLoadMethodAttribute), false)) return true;
            return false;
        }

        private static bool IsMutable(FieldInfo f)
        {
            if (f.IsLiteral) return false;
            if (f.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false) && f.Name.StartsWith("<>", StringComparison.Ordinal)) return false;
            if (!f.IsInitOnly) return true;
            return f.FieldType.IsGenericType && MutableCollections.Contains(f.FieldType.Name);
        }

        [Test]
        public void EveryMutableStaticHasAPlayModeReset()
        {
            var offenders = new List<string>();
            int scanned = 0;
            foreach (Type t in RuntimeTypes())
            {
                scanned++;
                if (AllowedByType(t) || HasReset(t)) continue;
                foreach (FieldInfo f in t.GetFields(AllStatic))
                    if (IsMutable(f) && !HasAllow(f)) offenders.Add(t.FullName + "." + f.Name);
            }

            Assert.Greater(scanned, 200, "scan found too few runtime types: reflection is broken");
            Assert.IsEmpty(offenders, "Mutable statics with no [RuntimeInitializeOnLoadMethod] reset in their type (needed for Enter Play Mode without domain reload). " +
                "Add a ResetStatics() with [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)], or [AllowStatic(\"why\")]:\n  " + string.Join("\n  ", offenders));
        }

        private static void Noop<T>(T _) { }

        [Test]
        public void ResetsDropEveryStaticListener()
        {
            var channels = new List<(object channel, PropertyInfo count)>();
            var events = new List<FieldInfo>();
            foreach (Type t in RuntimeTypes())
            {
                foreach (FieldInfo f in t.GetFields(AllStatic))
                {
                    if (f.IsLiteral) continue;
                    Type ft = f.FieldType;
                    if (ft.IsGenericType && ft.Name == "EventChannel`1")
                    {
                        object ch = f.GetValue(null);
                        if (ch == null) continue;
                        MethodInfo sub = ft.GetMethod("Subscribe");
                        Delegate noop = Delegate.CreateDelegate(sub.GetParameters()[0].ParameterType, typeof(StaticResetTests).GetMethod(nameof(Noop), BindingFlags.NonPublic | BindingFlags.Static).MakeGenericMethod(ft.GetGenericArguments()[0]));
                        sub.Invoke(ch, new object[] { noop });
                        channels.Add((ch, ft.GetProperty("ListenerCount")));
                    }
                    else if (typeof(Delegate).IsAssignableFrom(ft) && t.GetEvents(AllStatic).Any(e => e.Name == f.Name))
                    {
                        MethodInfo inv = ft.GetMethod("Invoke");
                        ParameterExpression[] ps = inv.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
                        Expression body = inv.ReturnType == typeof(void) ? (Expression)Expression.Empty() : Expression.Default(inv.ReturnType);
                        f.SetValue(null, Expression.Lambda(ft, body, ps).Compile());
                        events.Add(f);
                    }
                }
            }

            Assert.Greater(channels.Count, 10, "scan found no EventChannels: reflection is broken");
            Assert.Greater(events.Count, 3, "scan found no static events: reflection is broken");

            int ran = 0;
            foreach (Type t in RuntimeTypes())
                foreach (MethodInfo m in t.GetMethods(AllStatic))
                {
                    var attr = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                    if (attr == null || attr.loadType != RuntimeInitializeLoadType.SubsystemRegistration || m.GetParameters().Length != 0) continue;
                    m.Invoke(null, null);
                    ran++;
                }

            Assert.Greater(ran, 20, "no SubsystemRegistration resets found");
            var left = new List<string>();
            foreach (var (channel, count) in channels)
                if ((int)count.GetValue(channel) != 0) left.Add(channel.GetType().GetGenericArguments()[0].Name + " channel");
            foreach (FieldInfo f in events)
                if (f.GetValue(null) != null) left.Add(f.DeclaringType.Name + "." + f.Name);
            Assert.IsEmpty(left, "listeners survived the Play Mode resets:\n  " + string.Join("\n  ", left));
        }
    }
}
