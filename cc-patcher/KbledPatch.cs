using System;

namespace ControlCenterPatcher
{
    /// <summary>
    /// Byte-level IL patch for Control Center's KBLED.dll.
    ///
    /// 1. CC.InsydeDriver.Read_WMI13():
    ///    Maps BIOS keyboard type 6 (1-zone RGB) to type 7 so Page_LED displays the
    ///    full Tab_MultiZone UI (Static, Random, Breathe, Cycle, Wave, Dance, Tempo, Blink).
    ///
    /// 2. CC.KBModule..ctor():
    ///    Keeps KBModule's internal backend selector at 6 so all mode, color, and
    ///    brightness calls still use the 1-zone/WMI-103 (SetKBLED) backend instead of
    ///    the 4-zone WMI-4 backend.
    ///
    /// 3. CC.KBModule.SetZoneLeftColor / GetZoneLeftColor:
    ///    Redirects Zone 1 color get/set on the MultiZone Static tab to the WMI-103
    ///    backend's Left color so static color selection also updates the keyboard.
    /// </summary>
    public static class KbledPatch
    {
        private const int BlockLength = 88;
        private const int RequiredMaxStack = 4;

        // Original IL block in CC.InsydeDriver.Read_WMI13. -1 = wildcard.
        private static readonly int[] OriginalPattern =
        {
            0x06, 0x1F, 0x0F, 0x91, 0x19, 0x2E, -1,                                   // t == 3
            0x06, 0x1F, 0x0F, 0x91, 0x1F, 0x13, 0x2E, -1,                             // t == 19
            0x06, 0x1F, 0x0F, 0x91, 0x1F, 0x23, 0x2E, -1,                             // t == 35
            0x06, 0x1F, 0x0F, 0x91, 0x1F, 0x33, 0x2E, -1,                             // t == 51
            0x06, 0x1F, 0x0F, 0x91, 0x20, 0xF3, 0x00, 0x00, 0x00, 0xFE, 0x01, 0x2B, -1, // t == 243
            0x17,                                                                     // ldc.i4.1
            0x13, 0x06, 0x11, 0x06, 0x2C, -1,                                         // stloc.s 6; ldloc.s 6; brfalse.s
            0x7E, -1, -1, -1, -1, 0x7B, -1, -1, -1, -1, 0x19, 0x7D, -1, -1, -1, -1, 0x2B, -1, // KBType = 3
            0x7E, -1, -1, -1, -1, 0x7B, -1, -1, -1, -1, 0x06, 0x1F, 0x0F, 0x91, 0x7D, -1, -1, -1, -1 // KBType = t
        };

        private const int TokSupportBit = 52;
        private const int TokWmi13 = 57;
        private const int TokKbType = 63;

        // Patched IL block in Read_WMI13: maps type 6 -> 7 (Tab_MultiZone UI).
        private static readonly byte[] PatchedPrefix =
        {
            0x7E, 0, 0, 0, 0,            // 0  ldsfld  Global::support_bit
            0x7B, 0, 0, 0, 0,            // 5  ldfld   Support_BIT::wmi_13
            0x06,                        // 10 ldloc.0
            0x1F, 0x0F,                  // 11 ldc.i4.s 15
            0x91,                        // 13 ldelem.u1
            0x25,                        // 14 dup
            0x1C,                        // 15 ldc.i4.6
            0x33, 0x04,                  // 16 bne.un.s -> 22
            0x26,                        // 18 pop
            0x1D,                        // 19 ldc.i4.7  (MultiZone UI)
            0x2B, 0x1F,                  // 20 br.s -> 53
            0x25, 0x19, 0x2E, 0x19,      // 22 dup; ldc.i4.3; beq.s -> 51
            0x25, 0x1F, 0x13, 0x2E, 0x14, // 26 dup; ldc.i4.s 19; beq.s -> 51
            0x25, 0x1F, 0x23, 0x2E, 0x0F, // 31 dup; ldc.i4.s 35; beq.s -> 51
            0x25, 0x1F, 0x33, 0x2E, 0x0A, // 36 dup; ldc.i4.s 51; beq.s -> 51
            0x25, 0x20, 0xF3, 0x00, 0x00, 0x00, 0x2E, 0x02, // 41 dup; ldc.i4 243; beq.s -> 51
            0x2B, 0x02,                  // 49 br.s -> 53
            0x26,                        // 51 pop
            0x19,                        // 52 ldc.i4.3
            0x7D, 0, 0, 0, 0             // 53 stfld WMI_13::KBType
        };

        private const int NewTokSupportBit = 1;
        private const int NewTokWmi13 = 6;
        private const int NewTokKbType = 54;

        public enum State
        {
            Unpatched,
            Patched,
            Unknown
        }

        public static State Detect(byte[] dll)
        {
            if (FindOriginal(dll) >= 0)
                return State.Unpatched;
            if (FindPatched(dll) >= 0)
                return State.Patched;
            return State.Unknown;
        }

        public static bool TryApply(byte[] dll, out string error)
        {
            error = null;
            int offset = FindOriginal(dll);
            if (offset < 0)
            {
                error = FindPatched(dll) >= 0
                    ? "KBLED.dll is already patched."
                    : "The keyboard type check was not found. This Control Center version is not supported.";
                return false;
            }

            if (FindOriginal(dll, offset + 1) >= 0)
            {
                error = "The keyboard type check was found more than once. Patch aborted for safety.";
                return false;
            }

            int header = FindMethodHeader(dll, offset);
            if (header < 0)
            {
                error = "Could not find the method header for the keyboard type check.";
                return false;
            }

            byte[] tokSupportBit = Slice(dll, offset + TokSupportBit, 4);
            byte[] tokWmi13 = Slice(dll, offset + TokWmi13, 4);
            byte[] tokKbType = Slice(dll, offset + TokKbType, 4);

            // Find KBModule..ctor() assignment:
            //   ldarg.0; ldsfld support_bit; ldfld wmi_13; ldfld KBType; stfld _0008
            // Preceded by four: ldarg.0; newobj; stfld (<_0003>, <_0006>, <_000F>, <_0002>)
            int ctorLoadOffset = FindKbModuleCtorAssign(dll, tokSupportBit, tokWmi13, tokKbType);
            if (ctorLoadOffset < 0)
            {
                error = "Could not find KBModule constructor keyboard type assignment.";
                return false;
            }

            // Extract field tokens for _0006 (WMI-103 backend) and _0002 (WMI-4 backend)
            // Layout before ctorLoadOffset (which points to ldarg.0 before ldsfld):
            //   -44: ldarg.0; newobj(5); stfld _0003(5)   [11 bytes]
            //   -33: ldarg.0; newobj(5); stfld _0006(5)   [11 bytes] -> token at -26
            //   -22: ldarg.0; newobj(5); stfld _000F(5)   [11 bytes]
            //   -11: ldarg.0; newobj(5); stfld _0002(5)   [11 bytes] -> token at -4
            if (ctorLoadOffset < 44 ||
                dll[ctorLoadOffset - 33] != 0x02 || dll[ctorLoadOffset - 32] != 0x73 || dll[ctorLoadOffset - 27] != 0x7D ||
                dll[ctorLoadOffset - 11] != 0x02 || dll[ctorLoadOffset - 10] != 0x73 || dll[ctorLoadOffset - 5] != 0x7D)
            {
                error = "Unexpected KBModule constructor layout.";
                return false;
            }

            byte[] tokBackend103 = Slice(dll, ctorLoadOffset - 26, 4);
            byte[] tokBackend4 = Slice(dll, ctorLoadOffset - 4, 4);
            byte[] tokField0008 = Slice(dll, ctorLoadOffset + 17, 4);

            int setRgbLeft = FindTinyColorSetter(dll, tokBackend103, 2); // 1=SetRGBAllColor, 2=SetRGBLeftColor
            int setZoneLeft = FindTinyColorSetter(dll, tokBackend4, 1);  // 1=SetZoneLeftColor
            int getRgbLeft = FindFatColorGetter(dll, tokBackend103, 2);  // 1=GetRGBAllColor, 2=GetRGBLeftColor
            int getZoneLeft = FindFatColorGetter(dll, tokBackend4, 1);   // 1=GetZoneLeftColor
            int getSpeedPatch = FindSpeedSwitchConst(dll, tokField0008, true);
            int setSpeedPatch = FindSpeedSwitchConst(dll, tokField0008, false);

            if (setRgbLeft < 0 || setZoneLeft < 0 || getRgbLeft < 0 || getZoneLeft < 0 ||
                getSpeedPatch < 0 || setSpeedPatch < 0)
            {
                error = "Could not find KBModule zone color or speed methods.";
                return false;
            }

            // 1. Patch Read_WMI13(): map 6 -> 7
            byte[] block = new byte[BlockLength];
            Array.Copy(PatchedPrefix, block, PatchedPrefix.Length);
            Array.Copy(tokSupportBit, 0, block, NewTokSupportBit, 4);
            Array.Copy(tokWmi13, 0, block, NewTokWmi13, 4);
            Array.Copy(tokKbType, 0, block, NewTokKbType, 4);
            Array.Copy(block, 0, dll, offset, BlockLength);

            int maxStack = dll[header + 2] | (dll[header + 3] << 8);
            if (maxStack < RequiredMaxStack)
            {
                dll[header + 2] = RequiredMaxStack;
                dll[header + 3] = 0;
            }

            // 2. Patch KBModule..ctor(): replace 15-byte ldsfld/ldfld/ldfld with ldc.i4.6 + 14 NOPs
            dll[ctorLoadOffset + 1] = 0x1C; // ldc.i4.6
            for (int i = 2; i <= 15; i++)
                dll[ctorLoadOffset + i] = 0x00; // nop

            // 3. Redirect SetZoneLeftColor -> SetRGBLeftColor (13 bytes starting after tiny header)
            Array.Copy(dll, setRgbLeft + 1, dll, setZoneLeft + 1, 13);

            // 4. Redirect GetZoneLeftColor -> GetRGBLeftColor (14 bytes starting after 12-byte fat header)
            Array.Copy(dll, getRgbLeft + 12, dll, getZoneLeft + 12, 14);

            // 5. Enable KBModule.Speed getter/setter for KBType 6 (change ldc.i4.7 -> ldc.i4.6)
            dll[getSpeedPatch] = 0x1C;
            dll[setSpeedPatch] = 0x1C;

            return true;
        }

        private static int FindOriginal(byte[] dll, int start = 0)
        {
            int last = dll.Length - BlockLength;
            for (int i = start; i <= last; i++)
            {
                if (dll[i] != 0x06 || dll[i + 1] != 0x1F || dll[i + 2] != 0x0F || dll[i + 3] != 0x91 || dll[i + 4] != 0x19)
                    continue;
                if (Matches(dll, i, OriginalPattern))
                    return i;
            }
            return -1;
        }

        private static int FindPatched(byte[] dll)
        {
            int last = dll.Length - BlockLength;
            for (int i = 0; i <= last; i++)
            {
                if (dll[i] != 0x7E || dll[i + 14] != 0x25 || dll[i + 15] != 0x1C || dll[i + 16] != 0x33)
                    continue;

                bool ok = true;
                for (int j = 0; j < PatchedPrefix.Length && ok; j++)
                {
                    bool isToken = (j >= NewTokSupportBit && j < NewTokSupportBit + 4)
                        || (j >= NewTokWmi13 && j < NewTokWmi13 + 4)
                        || (j >= NewTokKbType && j < NewTokKbType + 4);
                    if (!isToken && dll[i + j] != PatchedPrefix[j])
                        ok = false;
                }
                for (int j = PatchedPrefix.Length; j < BlockLength && ok; j++)
                {
                    if (dll[i + j] != 0x00)
                        ok = false;
                }
                if (ok)
                    return i;
            }
            return -1;
        }

        private static int FindKbModuleCtorAssign(byte[] dll, byte[] t1, byte[] t2, byte[] t3)
        {
            int last = dll.Length - 21;
            for (int i = 44; i <= last; i++)
            {
                if (dll[i] == 0x02 &&
                    dll[i + 1] == 0x7E && BytesEqual(dll, i + 2, t1) &&
                    dll[i + 6] == 0x7B && BytesEqual(dll, i + 7, t2) &&
                    dll[i + 11] == 0x7B && BytesEqual(dll, i + 12, t3) &&
                    dll[i + 16] == 0x7D &&
                    dll[i - 33] == 0x02 && dll[i - 32] == 0x73 && dll[i - 27] == 0x7D &&
                    dll[i - 11] == 0x02 && dll[i - 10] == 0x73 && dll[i - 5] == 0x7D)
                {
                    return i;
                }
            }
            return -1;
        }

        // Matches tiny method: 36 02 7B <fieldTok> 03 6F <methodTok> 2A
        private static int FindTinyColorSetter(byte[] dll, byte[] fieldTok, int occurrence)
        {
            int found = 0;
            int last = dll.Length - 14;
            for (int i = 0; i <= last; i++)
            {
                if (dll[i] == 0x36 &&
                    dll[i + 1] == 0x02 &&
                    dll[i + 2] == 0x7B &&
                    BytesEqual(dll, i + 3, fieldTok) &&
                    dll[i + 7] == 0x03 &&
                    dll[i + 8] == 0x6F &&
                    dll[i + 13] == 0x2A)
                {
                    if (++found == occurrence)
                        return i;
                }
            }
            return -1;
        }

        // Matches fat method: 13 30 01 00 0E 00 00 00 ?? ?? ?? 11 02 7B <fieldTok> 6F <methodTok> 0A 06 2A
        private static int FindFatColorGetter(byte[] dll, byte[] fieldTok, int occurrence)
        {
            int found = 0;
            int last = dll.Length - 26;
            for (int i = 0; i <= last; i++)
            {
                if (dll[i] == 0x13 && dll[i + 1] == 0x30 &&
                    dll[i + 2] == 0x01 && dll[i + 3] == 0x00 &&
                    dll[i + 4] == 0x0E && dll[i + 5] == 0x00 && dll[i + 6] == 0x00 && dll[i + 7] == 0x00 &&
                    dll[i + 11] == 0x11 &&
                    dll[i + 12] == 0x02 &&
                    dll[i + 13] == 0x7B &&
                    BytesEqual(dll, i + 14, fieldTok) &&
                    dll[i + 18] == 0x6F &&
                    dll[i + 23] == 0x0A &&
                    dll[i + 24] == 0x06 &&
                    dll[i + 25] == 0x2A)
                {
                    if (++found == occurrence)
                        return i;
                }
            }
            return -1;
        }

        // Matches KBModule.get_Speed / set_Speed switch on _0008 (3, 7, 23) and returns the offset of ldc.i4.7 (0x1D).
        private static int FindSpeedSwitchConst(byte[] dll, byte[] field0008Tok, bool isGetter)
        {
            if (isGetter)
            {
                // 16 0A 02 7B <tok> 0C 08 0B 07 19 2E ?? 07 1D 2E ?? 07 1F 17 2E ??
                int last = dll.Length - 22;
                for (int i = 0; i <= last; i++)
                {
                    if (dll[i] == 0x16 && dll[i + 1] == 0x0A && dll[i + 2] == 0x02 && dll[i + 3] == 0x7B &&
                        BytesEqual(dll, i + 4, field0008Tok) &&
                        dll[i + 8] == 0x0C && dll[i + 9] == 0x08 && dll[i + 10] == 0x0B &&
                        dll[i + 11] == 0x07 && dll[i + 12] == 0x19 && dll[i + 13] == 0x2E &&
                        dll[i + 15] == 0x07 && dll[i + 16] == 0x1D && dll[i + 17] == 0x2E &&
                        dll[i + 19] == 0x07 && dll[i + 20] == 0x1F && dll[i + 21] == 0x17)
                    {
                        return i + 16;
                    }
                }
            }
            else
            {
                // 02 7B <tok> 0B 07 0A 06 19 2E ?? 06 1D 2E ?? 06 1F 17 2E ??
                int last = dll.Length - 20;
                for (int i = 0; i <= last; i++)
                {
                    if (dll[i] == 0x02 && dll[i + 1] == 0x7B &&
                        BytesEqual(dll, i + 2, field0008Tok) &&
                        dll[i + 6] == 0x0B && dll[i + 7] == 0x07 && dll[i + 8] == 0x0A &&
                        dll[i + 9] == 0x06 && dll[i + 10] == 0x19 && dll[i + 11] == 0x2E &&
                        dll[i + 13] == 0x06 && dll[i + 14] == 0x1D && dll[i + 15] == 0x2E &&
                        dll[i + 17] == 0x06 && dll[i + 18] == 0x1F && dll[i + 19] == 0x17)
                    {
                        return i + 14;
                    }
                }
            }
            return -1;
        }

        private static bool Matches(byte[] dll, int offset, int[] pattern)
        {
            for (int j = 0; j < pattern.Length; j++)
            {
                if (pattern[j] >= 0 && dll[offset + j] != pattern[j])
                    return false;
            }
            return true;
        }

        private static bool BytesEqual(byte[] dll, int offset, byte[] target)
        {
            for (int i = 0; i < target.Length; i++)
            {
                if (dll[offset + i] != target[i])
                    return false;
            }
            return true;
        }

        private static byte[] Slice(byte[] src, int offset, int length)
        {
            byte[] dst = new byte[length];
            Array.Copy(src, offset, dst, 0, length);
            return dst;
        }

        private static int FindMethodHeader(byte[] dll, int blockOffset)
        {
            int min = Math.Max(0, blockOffset - 8192);
            for (int p = blockOffset - 12; p >= min; p--)
            {
                bool fat = (dll[p] & 0x03) == 0x03 && (dll[p + 1] >> 4) == 3;
                if (!fat)
                    continue;

                if (dll[p + 11] != 0x11)
                    continue;

                int codeSize = BitConverter.ToInt32(dll, p + 4);
                int codeStart = p + 12;
                if (codeSize > 0 && codeStart + codeSize >= blockOffset + BlockLength)
                    return p;
            }
            return -1;
        }
    }
}
