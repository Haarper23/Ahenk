using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Ahenk.Services.Audio
{
    internal sealed class AudioMeter : IDisposable
    {
        struct MeterEntry
        {
            public IMeter Meter;
            public uint Pid;
        }

        readonly List<MeterEntry> entries = new List<MeterEntry>();
        readonly uint ownId = (uint)Process.GetCurrentProcess().Id;
        readonly Stopwatch clock = Stopwatch.StartNew();
        bool lastLocal;
        long refresh;

        public uint LastMatchedPid { get; private set; }
        public long LastMatchedProcessStartTicks { get; private set; }
        public string CurrentEndpointId { get; private set; }

        public float Read() { return ReadSource(false); }

        public float ReadSource(bool local)
        {
            try
            {
                if (clock.ElapsedMilliseconds >= refresh || local != lastLocal)
                {
                    refresh = clock.ElapsedMilliseconds + 1800;
                    lastLocal = local;
                    Dispose();

                    var devices = (IDevices)new Enumerator();
                    IDevice device = null;
                    try
                    {
                        devices.GetDefaultAudioEndpoint(0, 1, out device);
                        object obj;
                        var id = typeof(ISessionManager).GUID;
                        device.Activate(ref id, 23, IntPtr.Zero, out obj);
                        ISessions list = null;
                        try
                        {
                            ((ISessionManager)obj).GetSessionEnumerator(out list);
                            int count;
                            list.GetCount(out count);
                            for (int i = 0; i < count; i++)
                            {
                                object ctrl;
                                list.GetSession(i, out ctrl);
                                try
                                {
                                    uint pid;
                                    ((ISessionIdentity)ctrl).GetProcessId(out pid);
                                    if (pid == 0 || !(local ? pid == ownId : IsSpotify(pid)))
                                        continue;

                                    var meter = ctrl as IMeter;
                                    if (meter != null)
                                    {
                                        entries.Add(new MeterEntry { Meter = meter, Pid = pid });
                                        ctrl = null;
                                    }
                                }
                                catch (COMException) { }
                                finally
                                {
                                    if (ctrl != null) Marshal.ReleaseComObject(ctrl);
                                }
                            }
                        }
                        finally
                        {
                            if (list != null) Marshal.ReleaseComObject(list);
                            Marshal.ReleaseComObject(obj);
                        }
                    }
                    finally
                    {
                        if (device != null) Marshal.ReleaseComObject(device);
                        Marshal.ReleaseComObject(devices);
                    }
                }

                float peak = 0;
                float bestActivePeak = -1f;
                uint bestPid = 0;
                uint firstPid = entries.Count > 0 ? entries[0].Pid : 0;

                for (int i = 0; i < entries.Count; i++)
                {
                    float sample;
                    entries[i].Meter.GetPeakValue(out sample);
                    peak = Math.Max(sample, peak);
                    if (sample > 0.0005f && sample > bestActivePeak)
                    {
                        bestActivePeak = sample;
                        bestPid = entries[i].Pid;
                    }
                }

                uint chosenPid = bestPid != 0 ? bestPid : firstPid;
                if (chosenPid != LastMatchedPid)
                {
                    LastMatchedPid = chosenPid;
                    LastMatchedProcessStartTicks = chosenPid != 0 ? TryGetProcessStartTicks(chosenPid) : 0;
                }
                else if (chosenPid == 0)
                {
                    LastMatchedPid = 0;
                    LastMatchedProcessStartTicks = 0;
                }

                return peak;
            }
            catch (COMException)
            {
                Dispose();
                return 0;
            }
            catch (UnauthorizedAccessException)
            {
                Dispose();
                return 0;
            }
            catch (InvalidCastException)
            {
                Dispose();
                return 0;
            }
        }

        internal static long TryGetProcessStartTicks(uint pid)
        {
            if (pid == 0) return 0;
            try
            {
                using (var process = Process.GetProcessById((int)pid))
                {
                    if (process.HasExited) return 0;
                    return process.StartTime.ToFileTimeUtc();
                }
            }
            catch (ArgumentException) { return 0; }
            catch (InvalidOperationException) { return 0; }
            catch (System.ComponentModel.Win32Exception) { return 0; }
        }

        static bool IsSpotify(uint pid)
        {
            try
            {
                using (var process = Process.GetProcessById((int)pid))
                    return !process.HasExited && string.Equals(process.ProcessName, "Spotify", StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        public void Dispose()
        {
            for (int i = 0; i < entries.Count; i++)
                Marshal.ReleaseComObject(entries[i].Meter);
            entries.Clear();
            LastMatchedPid = 0;
            LastMatchedProcessStartTicks = 0;
        }
    }
}
