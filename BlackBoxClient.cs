#pragma warning disable

using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;

[assembly: AssemblyMetadata("Black Box client",
    "BlackBoxClient.cs, API version 1, https://github.com/JohnGilb/SailwindBlackBox (its comments taken out)" +
    " MIT License" +
    " Copyright (c) 2026 JohnGilb" +
    " Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the \"Software\"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:" +
    " The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software." +
    " THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.")]

namespace BlackBoxReports
{
    internal static class BlackBoxClient
    {
        internal static Mod Register(string modGuid)
        {
            return Register(modGuid, "BlackBox");
        }

        internal static Mod Register(string modGuid, string assemblyName)
        {
            return new Mod(modGuid, assemblyName);
        }

        internal sealed class Mod
        {
            private const int MostWaiting = 100;

            private readonly object _lock = new object();
            private readonly string _guid, _assemblyName;
            private readonly Dictionary<string, Buffer> _buffers = new Dictionary<string, Buffer>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> _failed = new HashSet<string>();
            private List<Action> _waiting = new List<Action>();
            private volatile object _mod;
            private Type _reports;

            internal Mod(string guid, string assemblyName)
            {
                _guid = guid;
                _assemblyName = assemblyName;
                try
                {
                    AppDomain.CurrentDomain.AssemblyLoad += Loaded;
                    foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                        Connect(assembly);
                }
                catch (Exception e)
                {
                    Failed("Register", e);
                }
            }

            private void Loaded(object sender, AssemblyLoadEventArgs loaded)
            {
                Connect(loaded.LoadedAssembly);
            }

            private void Connect(Assembly assembly)
            {
                try
                {
                    if (_mod != null || assembly.GetName().Name != _assemblyName)
                        return;
                    Type reports = assembly.GetType("BlackBox.Reports");
                    if (reports == null)
                        return;
                    lock (_lock)
                    {
                        if (_mod != null)
                            return;
                        _reports = reports;
                        _mod = reports.GetMethod("Register").Invoke(null, new object[] { _guid });
                        List<Action> waiting = _waiting;
                        _waiting = null;
                        foreach (Action call in waiting)
                            call();
                    }
                    AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
                }
                catch (Exception e)
                {
                    Failed("Register", e);
                }
            }

            internal bool Installed
            {
                get { return _mod != null; }
            }

            internal Buffer Buffer(string fileName, double maxMegabytes = 2, bool timestamps = false)
            {
                lock (_lock)
                {
                    Buffer buffer;
                    if (!_buffers.TryGetValue(fileName ?? "", out buffer))
                        _buffers[fileName ?? ""] = buffer = new Buffer(this);
                    Do("Buffer", delegate { buffer.Connect(Invoke("Buffer", fileName, maxMegabytes, timestamps)); });
                    return buffer;
                }
            }

            internal void AddFile(string fileName, Func<string> content, bool inSessions = false)
            {
                Call("AddFile", fileName, content, inSessions);
            }

            internal void AddBinaryFile(string fileName, Func<byte[]> content, bool inSessions = false)
            {
                Call("AddBinaryFile", fileName, content, inSessions);
            }

            internal void AddSummary(Func<string> lines)
            {
                Call("AddSummary", lines);
            }

            internal void OnReport(Action<string> callback)
            {
                Call("OnReport", callback);
            }

            internal void IncludeConfig(ConfigFile config, params string[] except)
            {
                Call("IncludeConfig", config, except);
            }

            internal void Mark(string text)
            {
                Call("Mark", text);
            }

            internal bool OpenWindow()
            {
                try
                {
                    return _mod != null && (bool)_reports.GetMethod("OpenWindow").Invoke(null, null);
                }
                catch (Exception e)
                {
                    Failed("OpenWindow", e);
                    return false;
                }
            }

            private void Call(string method, params object[] arguments)
            {
                Do(method, delegate { Invoke(method, arguments); });
            }

            private object Invoke(string method, params object[] arguments)
            {
                return _mod.GetType().GetMethod(method).Invoke(_mod, arguments);
            }

            internal void Do(string what, Action call)
            {
                Action safe = delegate
                {
                    try
                    {
                        call();
                    }
                    catch (Exception e)
                    {
                        Failed(what, e);
                    }
                };
                if (_mod == null)
                    lock (_lock)
                        if (_mod == null)
                        {
                            if (_waiting != null && _waiting.Count < MostWaiting)
                                _waiting.Add(safe);
                            return;
                        }
                safe();
            }

            internal bool Waits
            {
                get
                {
                    List<Action> waiting = _waiting;
                    return waiting == null || waiting.Count < MostWaiting;
                }
            }

            private void Failed(string what, Exception e)
            {
                try
                {
                    lock (_failed)
                        if (!_failed.Add(what))
                            return;
                    if (e is TargetInvocationException && e.InnerException != null)
                        e = e.InnerException;
                    BepInEx.Logging.Logger.CreateLogSource("Black Box client").LogWarning(_guid + ": " + what + " failed. " + e);
                }
                catch (Exception)
                {
                }
            }
        }

        internal sealed class Buffer
        {
            private readonly Mod _mod;
            private Func<bool> _enabled;
            private Action _clear;
            private Func<long> _size;
            private Func<List<string>> _lines;
            private volatile Action<string, bool> _write;

            internal Buffer(Mod mod)
            {
                _mod = mod;
            }

            internal void Connect(object buffer)
            {
                Type type = buffer.GetType();
                _enabled = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), buffer, type.GetProperty("Enabled").GetGetMethod());
                _clear = (Action)Delegate.CreateDelegate(typeof(Action), buffer, type.GetMethod("Clear"));
                _size = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), buffer, type.GetProperty("Size").GetGetMethod());
                _lines = (Func<List<string>>)Delegate.CreateDelegate(typeof(Func<List<string>>), buffer, type.GetMethod("Lines"));
                _write = (Action<string, bool>)Delegate.CreateDelegate(typeof(Action<string, bool>), buffer, type.GetMethod("Write"));
            }

            internal bool Enabled
            {
                get { return _write != null && _enabled(); }
            }

            internal long Size
            {
                get { return _write == null ? 0 : _size(); }
            }

            internal List<string> Lines()
            {
                return _write == null ? new List<string>() : _lines();
            }

            internal void Write(string line, bool header = false)
            {
                Action<string, bool> write = _write;
                if (write != null)
                    write(line, header);
                else if (_mod.Waits)
                    _mod.Do("Write", delegate { if (_write != null) _write(line, header); });
            }

            internal void Clear()
            {
                if (_write != null)
                    _clear();
                else
                    _mod.Do("Clear", delegate { if (_write != null) _clear(); });
            }
        }
    }
}
