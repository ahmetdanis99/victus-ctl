using System.Management;

namespace VictusCtl.Hardware;

public class HpBiosException(int returnCode) : Exception($"HP BIOS returned {returnCode}")
{
    public int ReturnCode { get; } = returnCode;
}

public static class HpBios
{
    private const string Scope = @"root\wmi";

    /// <summary>outputSize must be one of 0, 4, 128, 1024, 4096. Throws HpBiosException when rwReturnCode != 0.</summary>
    public static (int ReturnCode, byte[] Data) Call(int command, int commandType, byte[] input, int outputSize)
    {
        using var inCls = new ManagementClass(Scope, "hpqBDataIn", null);
        using var inData = inCls.CreateInstance();
        inData["Sign"] = new byte[] { 0x53, 0x45, 0x43, 0x55 };
        inData["Command"] = (uint)command;
        inData["CommandType"] = (uint)commandType;
        inData["Size"] = (uint)input.Length;
        // hpqBData is WmiSizeIs("Size"): length must equal Size or WMI says "Invalid parameter" (probe 2026-12-21).
        // Empty input keeps the 128-byte buffer, which the probe showed works for read queries.
        inData["hpqBData"] = input.Length > 0 ? input : new byte[128];

        using var cls = new ManagementClass(Scope, "hpqBIntM", null);
        foreach (ManagementObject inst in cls.GetInstances())
        {
            using (inst)
            {
                using var p = inst.GetMethodParameters($"hpqBIOSInt{outputSize}");
                p["InData"] = inData;
                using var res = inst.InvokeMethod($"hpqBIOSInt{outputSize}", p, null);
                using var o = (ManagementBaseObject)res["OutData"];
                int rc = Convert.ToInt32(o["rwReturnCode"]);
                // hpqBDataOut0 has no Data property; reading it threw "Not found" AFTER the command ran (2026-12-21).
                var data = outputSize == 0 ? Array.Empty<byte>() : o["Data"] as byte[] ?? Array.Empty<byte>();
                if (rc != 0) throw new HpBiosException(rc);
                return (rc, data);
            }
        }
        throw new InvalidOperationException("hpqBIntM instance not found");
    }
}
