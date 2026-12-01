using System.Buffers.Binary;

namespace HaloDeck.Core.Services;

public readonly record struct DsuMotionSample(
    ulong TimestampMicroseconds,
    float AccelX,
    float AccelY,
    float AccelZ,
    float GyroPitchDegPerSec,
    float GyroYawDegPerSec,
    float GyroRollDegPerSec);

public readonly record struct DsuPadState(
    ushort ButtonsMask,
    byte LeftTrigger,
    byte RightTrigger,
    short ThumbLX,
    short ThumbLY,
    short ThumbRX,
    short ThumbRY);

public readonly record struct DsuClientPacket(
    uint ClientId,
    uint MessageType,
    byte[] RequestedSlots,
    byte DataRequestFlags,
    byte DataRequestSlot,
    ulong DataRequestMac);

/// <summary>
/// Binary encoder/decoder for the Cemuhook / DSU (DualShock UDP) v1001 protocol.
/// </summary>
public static class DsuProtocolCodec
{
    public const ushort ProtocolVersion = 1001;
    public const uint MsgVersionInfo = 0x00100000u;
    public const uint MsgControllerInfo = 0x00100001u;
    public const uint MsgControllerData = 0x00100002u;

    public const int HeaderSize = 16;
    public const int MinPacketSize = 20;
    public const int VersionInfoPacketLength = 22;
    public const int ControllerInfoPacketLength = 32;
    public const int ControllerDataPacketLength = 100;

    private static ReadOnlySpan<byte> ClientMagic => "DSUC"u8;
    private static ReadOnlySpan<byte> ServerMagic => "DSUS"u8;

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        const uint poly = 0xEDB88320u;
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint crc = i;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ poly : (crc >> 1);
            }
            table[i] = crc;
        }
        return table;
    }

    public static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < data.Length; i++)
        {
            crc = (crc >> 8) ^ CrcTable[(crc ^ data[i]) & 0xFF];
        }
        return crc ^ 0xFFFFFFFFu;
    }

    public static bool TryParseClientPacket(ReadOnlySpan<byte> packet, out DsuClientPacket parsed)
    {
        parsed = default;
        if (packet.Length < MinPacketSize) return false;
        if (!packet[..4].SequenceEqual(ClientMagic)) return false;

        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(4, 2));
        if (version > ProtocolVersion) return false;

        ushort payloadLen = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(6, 2));
        int totalDeclaredLen = HeaderSize + payloadLen;
        if (payloadLen < 4 || totalDeclaredLen > packet.Length) return false;

        uint expectedCrc = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(8, 4));
        Span<byte> scratch = totalDeclaredLen <= 512
            ? stackalloc byte[totalDeclaredLen]
            : new byte[totalDeclaredLen];
        packet[..totalDeclaredLen].CopyTo(scratch);
        scratch.Slice(8, 4).Clear();
        if (ComputeCrc32(scratch) != expectedCrc) return false;

        uint clientId = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(12, 4));
        uint msgType = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(16, 4));

        if (msgType == MsgVersionInfo)
        {
            parsed = new DsuClientPacket(clientId, msgType, Array.Empty<byte>(), 0, 0, 0);
            return true;
        }

        if (msgType == MsgControllerInfo)
        {
            if (totalDeclaredLen < 24) return false;
            int count = BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(20, 4));
            if (count < 0 || count > 4 || 24 + count > totalDeclaredLen) return false;
            var slots = new byte[count];
            packet.Slice(24, count).CopyTo(slots);
            parsed = new DsuClientPacket(clientId, msgType, slots, 0, 0, 0);
            return true;
        }

        if (msgType == MsgControllerData)
        {
            if (totalDeclaredLen < 28) return false;
            byte flags = packet[20];
            byte slot = packet[21];
            ulong mac = 0;
            for (int i = 0; i < 6; i++)
            {
                mac |= (ulong)packet[22 + i] << (i * 8);
            }
            parsed = new DsuClientPacket(clientId, msgType, Array.Empty<byte>(), flags, slot, mac);
            return true;
        }

        return false;
    }

    public static byte[] BuildVersionResponse(uint serverId)
    {
        var buffer = new byte[VersionInfoPacketLength];
        WriteHeader(buffer, serverId, MsgVersionInfo, VersionInfoPacketLength - HeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(20, 2), ProtocolVersion);
        WriteCrc32(buffer);
        return buffer;
    }

    public static byte[] BuildControllerInfoResponse(
        uint serverId,
        byte slot,
        bool connected,
        byte battery = 0x05,
        ReadOnlySpan<byte> mac = default)
    {
        var buffer = new byte[ControllerInfoPacketLength];
        WriteHeader(buffer, serverId, MsgControllerInfo, ControllerInfoPacketLength - HeaderSize);
        WriteSlotHeader(buffer.AsSpan(20, 11), slot, connected, battery, mac);
        buffer[31] = 0;
        WriteCrc32(buffer);
        return buffer;
    }

    public static byte[] BuildControllerDataPacket(
        uint serverId,
        byte slot,
        uint packetNumber,
        in DsuMotionSample motion,
        in DsuPadState pad,
        bool connected = true,
        byte battery = 0x05,
        ReadOnlySpan<byte> mac = default)
    {
        var buffer = new byte[ControllerDataPacketLength];
        WriteControllerDataPacket(buffer, serverId, slot, packetNumber, motion, pad, connected, battery, mac);
        return buffer;
    }

    public static void WriteControllerDataPacket(
        Span<byte> buffer,
        uint serverId,
        byte slot,
        uint packetNumber,
        in DsuMotionSample motion,
        in DsuPadState pad,
        bool connected = true,
        byte battery = 0x05,
        ReadOnlySpan<byte> mac = default)
    {
        if (buffer.Length < ControllerDataPacketLength)
        {
            throw new ArgumentException($"Buffer must be at least {ControllerDataPacketLength} bytes.", nameof(buffer));
        }

        buffer[..ControllerDataPacketLength].Clear();
        WriteHeader(buffer, serverId, MsgControllerData, ControllerDataPacketLength - HeaderSize);
        WriteSlotHeader(buffer.Slice(20, 11), slot, connected, battery, mac);

        buffer[31] = connected ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(32, 4), packetNumber);

        ushort b = pad.ButtonsMask;
        // Byte 36: Back=0x01, L3=0x02, R3=0x04, Start=0x08, DUp=0x10, DRight=0x20, DDown=0x40, DLeft=0x80
        byte b1 = 0;
        if ((b & 0x0020) != 0) b1 |= 0x01; // Back / Select
        if ((b & 0x0040) != 0) b1 |= 0x02; // L3
        if ((b & 0x0080) != 0) b1 |= 0x04; // R3
        if ((b & 0x0010) != 0) b1 |= 0x08; // Start
        if ((b & 0x0001) != 0) b1 |= 0x10; // DPad Up
        if ((b & 0x0008) != 0) b1 |= 0x20; // DPad Right
        if ((b & 0x0002) != 0) b1 |= 0x40; // DPad Down
        if ((b & 0x0004) != 0) b1 |= 0x80; // DPad Left
        buffer[36] = b1;

        // Byte 37: L2=0x01, R2=0x02, L1=0x04, R1=0x08, Y(Tri)=0x10, B(Cir)=0x20, A(Cross)=0x40, X(Sq)=0x80
        byte b2 = 0;
        if (pad.LeftTrigger > 30) b2 |= 0x01;
        if (pad.RightTrigger > 30) b2 |= 0x02;
        if ((b & 0x0100) != 0) b2 |= 0x04; // LB
        if ((b & 0x0200) != 0) b2 |= 0x08; // RB
        if ((b & 0x8000) != 0) b2 |= 0x10; // Y
        if ((b & 0x2000) != 0) b2 |= 0x20; // B
        if ((b & 0x1000) != 0) b2 |= 0x40; // A
        if ((b & 0x4000) != 0) b2 |= 0x80; // X
        buffer[37] = b2;

        buffer[38] = (b & 0x0400) != 0 ? (byte)1 : (byte)0; // Guide
        buffer[39] = 0; // Touch button

        buffer[40] = MapStickAxis(pad.ThumbLX);
        buffer[41] = MapStickAxis(pad.ThumbLY);
        buffer[42] = MapStickAxis(pad.ThumbRX);
        buffer[43] = MapStickAxis(pad.ThumbRY);

        buffer[44] = (b & 0x0004) != 0 ? (byte)255 : (byte)0; // Analog DLeft
        buffer[45] = (b & 0x0002) != 0 ? (byte)255 : (byte)0; // Analog DDown
        buffer[46] = (b & 0x0008) != 0 ? (byte)255 : (byte)0; // Analog DRight
        buffer[47] = (b & 0x0001) != 0 ? (byte)255 : (byte)0; // Analog DUp
        buffer[48] = (b & 0x8000) != 0 ? (byte)255 : (byte)0; // Y
        buffer[49] = (b & 0x2000) != 0 ? (byte)255 : (byte)0; // B
        buffer[50] = (b & 0x1000) != 0 ? (byte)255 : (byte)0; // A
        buffer[51] = (b & 0x4000) != 0 ? (byte)255 : (byte)0; // X
        buffer[52] = (b & 0x0200) != 0 ? (byte)255 : (byte)0; // R1
        buffer[53] = (b & 0x0100) != 0 ? (byte)255 : (byte)0; // L1
        buffer[54] = pad.RightTrigger;                         // R2
        buffer[55] = pad.LeftTrigger;                          // L2

        // 56..67: Touchpad 1 & 2 (all zeros)
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(68, 8), motion.TimestampMicroseconds);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(76, 4), motion.AccelX);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(80, 4), motion.AccelY);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(84, 4), motion.AccelZ);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(88, 4), motion.GyroPitchDegPerSec);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(92, 4), motion.GyroYawDegPerSec);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(96, 4), motion.GyroRollDegPerSec);

        WriteCrc32(buffer[..ControllerDataPacketLength]);
    }

    private static byte MapStickAxis(short raw)
    {
        int scaled = (raw + 32768) * 255 / 65535;
        return (byte)Math.Clamp(scaled, 0, 255);
    }

    private static void WriteHeader(Span<byte> buffer, uint serverId, uint msgType, int payloadLength)
    {
        ServerMagic.CopyTo(buffer[..4]);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(4, 2), ProtocolVersion);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(6, 2), (ushort)payloadLength);
        buffer.Slice(8, 4).Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(12, 4), serverId);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(16, 4), msgType);
    }

    private static void WriteSlotHeader(
        Span<byte> slotSpan,
        byte slot,
        bool connected,
        byte battery,
        ReadOnlySpan<byte> mac)
    {
        slotSpan[0] = slot;
        slotSpan[1] = connected ? (byte)2 : (byte)0; // 2 = Connected
        slotSpan[2] = connected ? (byte)2 : (byte)0; // 2 = DualShock 4 (full 6-axis gyro)
        slotSpan[3] = connected ? (byte)1 : (byte)0; // 1 = USB
        if (mac.Length >= 6)
        {
            mac[..6].CopyTo(slotSpan.Slice(4, 6));
        }
        else
        {
            slotSpan[4] = 0x48; // 'H'
            slotSpan[5] = 0x44; // 'D'
            slotSpan[6] = 0x57; // 'W'
            slotSpan[7] = 0x35; // '5'
            slotSpan[8] = 0x00;
            slotSpan[9] = slot;
        }
        slotSpan[10] = connected ? battery : (byte)0x00;
    }

    private static void WriteCrc32(Span<byte> packet)
    {
        packet.Slice(8, 4).Clear();
        uint crc = ComputeCrc32(packet);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.Slice(8, 4), crc);
    }
}
