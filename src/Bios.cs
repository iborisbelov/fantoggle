using System;
using System.Collections.Generic;
using System.Management;
using System.Threading;

namespace FanToggle
{
    public interface IBios
    {
        /// <summary>Runs one BIOS command. outSize is 0, 4 or 128. Throws BiosException when the answer is neither 0 nor alsoFine.</summary>
        byte[] Call(int commandType, byte[] data, int outSize, int alsoFine = 0);
    }

    public sealed class BiosException : Exception
    {
        /// <summary>Key of the text for people; Detail goes into its placeholder. Message is for the log.</summary>
        public readonly string Key, Detail;
        public BiosException(string key, string detail, Exception inner = null) : base(key + " " + detail, inner) { Key = key; Detail = detail; }
    }

    /// <summary>HP's WMI door to the BIOS. Works only with administrator rights.</summary>
    public sealed class WmiBios : IBios
    {
        const uint Command = 0x20008;
        readonly object _gate = new object();
        static readonly byte[] Sign = { 0x53, 0x45, 0x43, 0x55 }; // "SECU"

        public byte[] Call(int commandType, byte[] data, int outSize, int alsoFine = 0)
        {
            string method = "hpqBIOSInt" + outSize;
            Monitor.Enter(_gate); // the modes and the readings come from different threads
            try
            {
                ManagementScope scope = new ManagementScope(@"root\wmi");
                scope.Connect();
                using (ManagementClass inputClass = new ManagementClass(scope, new ManagementPath("hpqBDataIn"), null))
                using (ManagementObject input = inputClass.CreateInstance())
                using (ManagementObject bios = FindBios(scope))
                {
                    input["Sign"] = Sign;
                    input["Command"] = Command;
                    input["CommandType"] = (uint)commandType;
                    input["Size"] = (uint)data.Length;
                    input["hpqBData"] = data;

                    using (ManagementBaseObject args = bios.GetMethodParameters(method))
                    {
                        args["InData"] = input;
                        using (ManagementBaseObject result = bios.InvokeMethod(method, args, null))
                        using (ManagementBaseObject output = (ManagementBaseObject)result["OutData"])
                        {
                            uint code = Convert.ToUInt32(output["rwReturnCode"]);
                            if (code != 0 && code != alsoFine)
                                throw new BiosException("BiosRejected", string.Format("0x{0:X2}: {1}", commandType, code));
                            return outSize == 0 ? new byte[0] : (byte[])output["Data"];
                        }
                    }
                }
            }
            catch (ManagementException e)
            {
                throw new BiosException("BiosUnavailable", e.Message, e);
            }
            catch (UnauthorizedAccessException e)
            {
                throw new BiosException("NeedAdmin", "", e);
            }
            catch (System.Runtime.InteropServices.COMException e)
            {
                throw new BiosException("BiosUnavailable", e.Message, e);
            }
            finally { Monitor.Exit(_gate); }
        }

        static ManagementObject FindBios(ManagementScope scope)
        {
            using (ManagementObjectSearcher search = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM hpqBIntM")))
            using (ManagementObjectCollection found = search.Get())
                foreach (ManagementObject o in found) return o;
            throw new BiosException("BiosUnavailable", "hpqBIntM");
        }
    }

    /// <summary>Stands in for the hardware in --demo and in tests.</summary>
    public sealed class FakeBios : IBios
    {
        public readonly List<string> Calls = new List<string>();
        public int FailOn = -1;

        public byte[] Call(int commandType, byte[] data, int outSize, int alsoFine = 0)
        {
            if (commandType == FailOn) throw new BiosException("BiosRejected", "test");
            if (commandType == 0x2D) { byte[] fans = new byte[outSize]; fans[0] = 31; fans[1] = 26; return fans; }
            lock (Calls) Calls.Add(commandType.ToString("X2") + ":" + BitConverter.ToString(data));
            return new byte[outSize];
        }
    }

    /// <summary>The few commands this program uses, by name.</summary>
    public sealed class Omen
    {
        readonly IBios _bios;
        public Omen(IBios bios) { _bios = bios; }

        public void SetMode(byte mode) { _bios.Call(0x1A, new byte[] { 0xFF, mode, 0, 0 }, 0); }
        public void SetMaxFan(bool on) { _bios.Call(0x27, new byte[] { (byte)(on ? 1 : 0), 0, 0, 0 }, 0); }
        public void SetGpuPower(bool tgp, bool dynamicBoost)
        {
            _bios.Call(0x22, new byte[] { (byte)(tgp ? 1 : 0), (byte)(dynamicBoost ? 1 : 0), 1, 87 }, 0);
        }

        /// <summary>
        /// Sets both fans directly, in hundreds of rpm; zeros give control back to the laptop. Board 878A answers 46
        /// and the Hub calls this unsupported, yet the fans follow: 40/40 gave 4000 rpm within four seconds.
        /// </summary>
        public void SetFanLevels(byte cpu, byte gpu) { _bios.Call(0x2E, new byte[] { cpu, gpu, 0, 0 }, 0, 46); }

        /// <summary>Asking for the fan count keeps the chosen mode alive; without it the BIOS reverts in about two minutes.</summary>
        public int Heartbeat() { return _bios.Call(0x10, new byte[4], 4)[0]; }

        public bool GetMaxFan() { return (_bios.Call(0x26, new byte[4], 4)[0] & 1) == 1; }
        public byte[] GetFanLevels()
        {
            byte[] d = _bios.Call(0x2D, new byte[4], 128);
            return new byte[] { d[0], d[1] };
        }
        /// <summary>A sensor of the BIOS in degrees; the self-test compares it with the others.</summary>
        public int GetTemperature() { return _bios.Call(0x23, new byte[] { 1, 0, 0, 0 }, 4)[0]; }
        public byte[] GetDesignData() { return _bios.Call(0x28, new byte[4], 128); }
    }
}
