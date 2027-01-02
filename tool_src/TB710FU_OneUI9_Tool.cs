// TB710FU One UI 9.0 All-in-One Installer, Diagnostics, Backup & Restore Tool (v2.2.1)
// Target: Lenovo Xiaoxin Pad Pro GT 11.1 / Yoga Tab (TB710FU, PRC & ROW)
// v2.2.1: Hotfix release (QTI Bluetooth Audio HAL + pcmConfig codec switch fix, BT Game/Moonlight mute fix,
//         USB OTG FAT32/exFAT/NTFS, External Display EN default, UHQ hide & reset, Samsung Pass disable & Autofill migration)
//         + AssemblyInfo PE version metadata + retains full 4-partition AVB auto-resign & abl_a key gate
// Built with native Windows .NET Framework 4.x WinForms (zero external runtime dependencies)
// License: MIT (Open-source, readable single-file source included in release)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

[assembly: AssemblyTitle("TB710FU One UI 9.0 Installer Tool")]
[assembly: AssemblyDescription("Open-source EDL/9008 Installer, Diagnostics, Backup & Restore Utility for Lenovo TB710FU (One UI 9.0)")]
[assembly: AssemblyCompany("TB710FU-OneUI9 Open-Source Project")]
[assembly: AssemblyProduct("TB710FU One UI 9.0 Release v2.2.1")]
[assembly: AssemblyCopyright("MIT License - TB710FU-OneUI9 Project")]
[assembly: AssemblyVersion("2.2.1.0")]
[assembly: AssemblyFileVersion("2.2.1.0")]
[assembly: AssemblyInformationalVersion("2.2.1")]

namespace TB710FUOneUI9Tool
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Headless self-test modes for automated avbtool cross-verification:
            //   TB710FU_OneUI9_Tool.exe --test-resign <in_vbmeta_sys> <out_vbmeta_sys> <target_ri> [dev_pvmfw] [dev_vbmeta_sys]
            //   TB710FU_OneUI9_Tool.exe --test-resign-footer <in_img> <out_img> <target_ri> <part_name>
            if (args != null && args.Length >= 4 && args[0] == "--test-resign")
            {
                try
                {
                    byte[] inVb = File.ReadAllBytes(args[1]);
                    ulong targetRi = ulong.Parse(args[3]);
                    byte[] devPvmfw = (args.Length >= 5 && !string.IsNullOrEmpty(args[4]) && File.Exists(args[4])) ? File.ReadAllBytes(args[4]) : null;
                    byte[] devVbSys = (args.Length >= 6 && !string.IsNullOrEmpty(args[5]) && File.Exists(args[5])) ? File.ReadAllBytes(args[5]) : null;
                    bool pvmfwChanged;
                    string summary;
                    byte[] outVb = AvbResigner.ResignVbmetaSystem(inVb, targetRi, devPvmfw, devVbSys, out pvmfwChanged, out summary);
                    File.WriteAllBytes(args[2], outVb);
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[2] + ".err.txt", ex.ToString(), Encoding.UTF8);
                    return 2;
                }
            }
            if (args != null && args.Length >= 5 && args[0] == "--test-resign-footer")
            {
                try
                {
                    ulong targetRi = ulong.Parse(args[3]);
                    string detail;
                    AvbResigner.ResignFooterPartitionFileRsa4096(args[1], args[2], targetRi, args[4], false, out detail);
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[2] + ".err.txt", ex.ToString(), Encoding.UTF8);
                    return 2;
                }
            }
            if (args != null && args.Length >= 2 && args[0] == "--test-check-key")
            {
                try
                {
                    byte[] vb = File.ReadAllBytes(args[1]);
                    string sha1 = AvbResigner.ReadVbmetaPublicKeySha1(vb, 0);
                    if (args.Length >= 3) File.WriteAllText(args[2], sha1 ?? "", Encoding.UTF8);
                    if (sha1 == AvbResigner.ExpectedTestKeyRsa4096Sha1) return 0;
                    if (sha1 == AvbResigner.LenovoProdKeyRsa4096Sha1) return 10;
                    return 11;
                }
                catch (Exception ex)
                {
                    if (args.Length >= 3) File.WriteAllText(args[2] + ".err.txt", ex.ToString(), Encoding.UTF8);
                    return 2;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }

    /// <summary>
    /// Pure .NET 4.x AVB 2.0 resigner using the public AOSP test keys:
    /// - testkey_rsa2048.pem (for vbmeta_system_a)
    /// - testkey_rsa4096.pem (for chained boot_a / recovery_a AVBf footer VBMeta)
    /// Allows devices with higher rollback indices (e.g. Pixel OS / newer ZUI updates)
    /// or updated pvmfw_a to boot cleanly without increasing any rollback index beyond the device's own values.
    /// </summary>
    internal static class AvbResigner
    {
        private const string AospTestKeyRsa2048Xml =
            "<RSAKeyValue><Modulus>xlVR3TIkouAOvH79vaJTgFhpfvVKQIeVkFRZPVXK/zY0Gvrh4JAqGjJoW/PfrQv5sdD36qtHH3a+G5hLZ6Ni+t/mtfjucxZfuLGC3kmJ1T3XqEKZgXXI2IR7vVSoImREvDQGEDyJwtHzLANlkbGg0cghVhWZSCAndO8BenalC2v94/rtDfkPekH6dgU3Sf40T0sBSeSY94mOzTaqOR2pfV1rWlLRdWmo33zeHBv52Rlbt0dMuXAureXWiHztkm5GCBC1dgM+CaxNtizNEgC91KcD0xuRCCM2WxH+r1lpszyIJDctYbrFmVEYl/kjQpafhy7Nsk1fqSTyRdriZSYmTQ==</Modulus><Exponent>AQAB</Exponent><P>6zufthmo1pqC6i98h1FGzHFmvXIkDIOyvrDfIYiYNliO7hzhZj3l6w7aQ/cUDinRzsWFAXmg5vWsG4cQ+nfpykvhoZ4rztxqpN+rrdZkC6OhNmmv0ukFFuQvvD/EbuOlD9yWkDywfMcZCz+d6XGg60LsTXXwWJGC8P+N2GUzIv0=</P><Q>19e/Kg3WmmV9PbFHxA6NJn5DflL/5IC0y4GcfHeXSofZtsGNy8zUw0NaOdEPJpiGJG6L4oDu2p+JvT35ekHeDkPo6/uWz8t3HRL9VyZVa2JrYcrzLyIsa2iSgFkpDkBoVfaJBTz60LiHr0aclhAqo3CAJTOHz6AdfljjqgOJOZE=</Q><DP>YpOx8lX+czB8/Da6MNrWmIZNT8atZLEsDs2ANEVRxDSIcTCZJId7+m1W+nRoaycLTWNowZ1+2ErLvR10+AGYb7Ys79Wg9idYaY9yGn9lnZsMzAiuLeyIvXcSqgjvAKlVWrhOQFOughvNWvFl85YyoWSCMlPiTLtt7CCsCKsgKuE=</DP><DQ>YHSKehmbCH5IHJSntIaoL0aHlOE0d4HIyZTPQJQU6PqSoWgXnLaZcfUcUfAJ7D6G26sHGh5yHwLig845OZhLymYwpZxVxeBwB28gBZ0c2RMvV5FhYXPNE+a0aWTuwu6ncZrtmoiosTN1dy9/9FOfKlCxA27mxzMPWxIQEz7nSPE=</DQ><InverseQ>cQSIyb+Gv1PjWFtCL8thqdaeUXDW576iwq4XxtdC7Gecc24VP9z738C9aGCobps4Qe76n8g+tibi0ExiXCzKHidcLIaAMktssh/MrAoBYK0f0vCfINWE6jAYf2yF1H6xbcTD3vF5/TYoAfhWU0A0SYFXixA2pZa+xitwWbas50s=</InverseQ><D>vpCYGgrl/MGAJ0l1kNH5nWZV5zDUaXBdGtKQ9EgMxm9UXWAVzGl4qrcoYsHOdzz8bAg3TXnI2siDHYyVVz08C4U67joDEv26d4HIFsFd+FB1eCyVxjhgBPo20tIWwwTIrnTmJo+kZlbIac/Rtc2QkkDTFx2lrBGJF+fV6c86Ad/OJ0bpdkIBLcM1DUfV5ac4LSQS5N0gApL7DZkPw1vCFh1y4PLy59S81Sdntwdeh+DKBNkwh8anzIK9NyA0USaIJHp0LkLBYXr2E6P5ich0lmr1YMzBxvSOZvnnqReFsoY9WOFsigLjCPvXRwF/4ey7fFxQkAoeQ25FRsxq9+LFgQ==</D></RSAKeyValue>";

        private const string AospTestKeyRsa4096Xml =
            "<RSAKeyValue><Modulus>2ASv49OEbH4NiT3CjNMSVeliyfEPXswWcqtEfCxlSpS1FisAuwbvEwdTTPlkuSh6G4SYiNhnpCP5p0vcSg/3OhiuVKgV/rCtrDXaO60nvK/o0y83NNZRK2xaJ9eWBq9ruIDK+jC0sYWzTaqqwxY0Grjnx/r5CXerl5PrRK7PILzwgBHbIwxHcblt1ntgR4cWVpO3wiqasEwBDDDYk4fw7W6LvjBb9qav3YB8RV6PkZNeRP64ggfuecq/MXNiWOPNxLzCER2hSr/+J32h9jWjXsrcVy8+8Mldhmr4r2an7c247aFfupuFGtUJrpROO8/LXMl5gPfMpkqoatjTMRH59gJjKhot0RpmGxZBvb33TcBK5SdJX39Y4yct5clmDlI4Fjj7FutTP+b96aJeJVnYeUX/A0wmogBajsJRoRX5e/RcgZsYRzXYLQXprQ81dBWjjovMJ9p8XeT6BNMFC7o6sklFL0fHDUE/l4BNP8G1u3BfpzevSCISRS71D4eS4oQB+RIPFBUkzomZ7rnEF3BwFeq+xmwfYrP0LRaH+1YeRauuMuReke1TZl697a3mEjkNg8noa2wtpe7EWmaujJfXDWxJx/XEkjGLCe4z2qk3tkkY+A5gRcgzke8gVxC+eC2DJtbKYfkv4L8FMFJaEhwAp13MfC7FlYujO/BDLl7dANs=</Modulus><Exponent>AQAB</Exponent><P>7Zai+yjj8xit24aO9Tf3mZBXBjSaDodjC2KS1yCcAIXp6S7aH0wZipyZpQjys3zaBQyMRYFGbQqIfVAa6inWyDoofbAJHMu5BVcHFBPZvSS5YhDjc8XZ5dqSCxzIz9opIqAbm+b4aEV/3A3Jki5Dy8y/5j21GAK4Y4mqQOYzne7bDGi3Hyu041MGM4qfIcIkS5N1eHW4sDZJh6+K5tuxN5TX3nDZSpm9luNH8mLGgKAZ15b1LqXAtM5ycoBY9Hv082suPPomO+r0ybdRX6nDSH8+11y2KiP2kdVIUHCGkwlqgrux5YZyjCZPwOvEPhzSoOS+vBiFUVXA8idnxNLk1Q==</P><Q>6MIihDSXx+350fWqhQ/3Qc6gA/t2C15JwJ9+uFWA+gjdc/hn5HcmnmBJN4R04nLG/aU9SQur87a4mnC/Mp9JIARjHlZ/WNT4U0sJyPEVRg5UZ9VajAucWwi0JyJYCO1EMMy68Jp8qlTriK/L7nbD86JJ5ASxjojiN/0psK/Pk60FRr+shKPi3jRQ1BDjDtAxOfo4ctf/nFbUM4bY0FNPQMP7WesoSKU0NBCRR6d0d2tqYflMjIQHx+N74P5jEdSCHTVGQm+dj47pUt3lLPLWc0bX1G/GekwXP4NUsR/70HsibwxkNnK2TSGzkt2rcOnutP125rJu6WpV7SNrq9rm7w==</Q><DP>HzETnJ21r4ih6pwz0IXUf9ivVCU7xISJwEjktlGVqYvrNa3s/Qbko4oDseMG2gGeLeOD1uwt7srfOHR31B5CEG9yOW4PBDTKyaSvTTd98pMLs5A8DEsBXGfhnIve4Urm86DJfyJHoojdTGqS+BoS1ILA/t1DFS/mPUspivOt+yIMqAhnYjQ+v0l7GvEsCyaN1U46seHiqV+3L5UgS0a0cXOdE5sFLAIbHeAg5fWJ0gEy41byQXmJXzNrWxT2mMJdWkfL/j1pH5ytHn5utHx5It9xxJxrXgTyrhquL8FWKZ+m2BsEM/n+t9+fwNgzH2RxUqY1VERz3EXB2wjJWtHFMQ==</DP><DQ>tuXmDZDuO/JqPmwWxFyZZKKi5r4wMhqzRaOPBfZaVR+mNLzblpFyTT1IC1IQLukWKLYxhDahte68/M7fzz2PTpNj97DsfLdNMtZiJ/4ZQ2V7OeRTNHzjLj2WorHAD7Oxw878jpg2ofn84vmQ/B9jNw0tlvmBNImniWtr2SUtrdNltARl4gyN9yGQ6jMi2L8MD4zp0oScnRM1yA+MS5dLTY8y8aNxkjQO42KpZm7VfAlyHO6zEi+llZLSAyiiXJ5qZ903Cnl+jBI2kiE/NqTTkt32Nz5l7i/gjM38PPru+xHnKu/Hx2k4iz+SRjPdxeps4tfRGNLZiJ1ATAlrUC3BDQ==</DQ><InverseQ>oNCmjpG/E9+qsz67YG36LtBNg7n3aS9boJg+HnThSkAeXwxUIS50hFUiatylIOJFrF2qUHbAXepC3cUviujEKywc6+LX9HO1AhdQM1pOsFzBMWfJkW9kZBmWEAdg3coRQd0z5p6vQlvCQqvupMYP8JFOLLzOCV84HKlaEn+NkCZfgfcGnloYNAU1sdNZWpeHbPPB7xCphNIpORsIg26+xLww8BOlG2bUHCKEkyCGQ4GKlRX0dgwIaN8FyUbDl4eN95RCfF+3Ag8654BW0J5Sq6cDC14JtEiFHPjX+aaDDN63yxSu+7f6G+MPuT8ESnKEp4sgMax3em8MpGAPFbsnbw==</InverseQ><D>FqC/D/1rJLY7ksG+bGP7yrYM3Bx9QK/eNhrMrLk1zw8uvOi6Rd0fE/4zcp+5NlAQImvMUqFgkegW0bh3leaAPjyxnjqRO0Gkn6JwfsnPnMtMdzq97LH6hLLv6raBh6e+f/A10ulhNCtOMfeLta3QvW/bD66xgZVgixs6jNJG7iX8h13Xd59kqHwFDm+UEUoMQ/trR1KRK6B6h51iQmn+CdEHoF+OcpLZXzmDSvzxyw0F1fJcv3o3N9jOGE7+4VLTjiU7qvFQoPTlmZtmaNULjPVxCUzwqeZd/qOb8zusoZNoKLQ7w99gnQPt5LSyUT+eDNUp/iF29YBijfaygLRiW3p1iD5TTm4UIJG8BvPUHfua3zF7Ij79R5dbSvrasIw/Nvx9/xJWmjJ8BwqXqBkqfeTm5QKAY84zD9irG7yknS/Dv639XN7jsPfgxXLYdEgPMt2cyNdYCbW9kDBlKwp8uZ+LDxhm3N8d/DXS4cG5DymcutDok+INpDaXWHSIrZgDC9qLbbYheACTOgK2j5PGFc5Dy05LKC92szwcmuZSKAyNh90L07Ur6V5Fz8inIbA0lmG3an6Zagv19A46dv2XfI6TeSOvtWkpqU5m8MfyU5ZWNTfPRUWSyHcaIdpPNSz4l4ROrkW44qCVJW5xFiKWNstjdgpZsaY4dPyHF3dVyJk=</D></RSAKeyValue>";

        public static ulong ReadU64BE(byte[] b, int off)
        {
            ulong v = 0;
            for (int i = 0; i < 8; i++) v = (v << 8) | b[off + i];
            return v;
        }

        public static uint ReadU32BE(byte[] b, int off)
        {
            return ((uint)b[off] << 24) | ((uint)b[off + 1] << 16) | ((uint)b[off + 2] << 8) | b[off + 3];
        }

        public static void WriteU64BE(byte[] b, int off, ulong v)
        {
            for (int i = 7; i >= 0; i--) { b[off + i] = (byte)(v & 0xFF); v >>= 8; }
        }

        public const string ExpectedTestKeyRsa4096Sha1 = "2597C218AAE470A130F61162FEAAE70AFD97F011";
        public const string LenovoProdKeyRsa4096Sha1   = "8FCB864F11F53ED11284615FB67685522085D3A2";

        public static ulong ReadRollbackIndex(byte[] b, int baseOff)
        {
            if (b == null || b.Length < baseOff + 128) return 0;
            if (Encoding.ASCII.GetString(b, baseOff, 4) != "AVB0") return 0;
            return ReadU64BE(b, baseOff + 112);
        }

        public static string ReadVbmetaPublicKeySha1(byte[] b, int baseOff)
        {
            if (b == null || b.Length < baseOff + 256) return null;
            if (Encoding.ASCII.GetString(b, baseOff, 4) != "AVB0") return null;
            long authSz = (long)ReadU64BE(b, baseOff + 12);
            long auxSz  = (long)ReadU64BE(b, baseOff + 20);
            long pkOff  = (long)ReadU64BE(b, baseOff + 64);
            long pkSz   = (long)ReadU64BE(b, baseOff + 72);
            if (authSz < 0 || auxSz <= 0 || pkOff < 0 || pkSz <= 0) return null;
            long absOff = baseOff + 256 + authSz + pkOff;
            if (absOff + pkSz > b.Length || pkOff + pkSz > auxSz) return null;
            using (var sha1 = SHA1.Create())
            {
                byte[] h = sha1.ComputeHash(b, (int)absOff, (int)pkSz);
                return BitConverter.ToString(h).Replace("-", "").ToUpperInvariant();
            }
        }

        public static bool TryParseAvbFooter(byte[] tailBlock, out ulong origImgSize, out ulong vbOffset, out ulong vbSize)
        {
            origImgSize = 0; vbOffset = 0; vbSize = 0;
            if (tailBlock == null || tailBlock.Length < 64) return false;
            int fOff = tailBlock.Length - 64;
            if (Encoding.ASCII.GetString(tailBlock, fOff, 4) != "AVBf") return false;
            origImgSize = ReadU64BE(tailBlock, fOff + 12);
            vbOffset = ReadU64BE(tailBlock, fOff + 20);
            vbSize = ReadU64BE(tailBlock, fOff + 28);
            return origImgSize > 0 && vbSize >= 256;
        }

        private static bool TryFindHashDescriptorInVbmeta(byte[] vb, int baseOff, string targetName,
            out int imgSizeOff, out ulong imgSize, out int saltOff, out byte[] salt, out int digOff, out byte[] dig)
        {
            imgSizeOff = -1; imgSize = 0; saltOff = -1; salt = null; digOff = -1; dig = null;
            if (vb == null || vb.Length < baseOff + 256) return false;
            if (Encoding.ASCII.GetString(vb, baseOff, 4) != "AVB0") return false;
            long authSz = (long)ReadU64BE(vb, baseOff + 12);
            long auxSz = (long)ReadU64BE(vb, baseOff + 20);
            long descOff = (long)ReadU64BE(vb, baseOff + 96);
            long descSz = (long)ReadU64BE(vb, baseOff + 104);
            long auxStart = baseOff + 256 + authSz;
            if (auxStart + auxSz > vb.Length) return false;

            long off = descOff;
            while (off + 16 <= descOff + descSz)
            {
                long abs = auxStart + off;
                ulong tag = ReadU64BE(vb, (int)abs);
                long nbytes = (long)ReadU64BE(vb, (int)abs + 8);
                if (nbytes < 0 || abs + 16 + nbytes > auxStart + auxSz) break;
                if (tag == 2 && nbytes >= 116)
                {
                    int body = (int)abs + 16;
                    ulong isz = ReadU64BE(vb, body);
                    string halg = Encoding.ASCII.GetString(vb, body + 8, 32).TrimEnd('\0');
                    int pnLen = (int)ReadU32BE(vb, body + 40);
                    int sLen = (int)ReadU32BE(vb, body + 44);
                    int dLen = (int)ReadU32BE(vb, body + 48);
                    int pStart = body + 116;
                    if (pStart + pnLen + sLen + dLen <= body + nbytes)
                    {
                        string pname = Encoding.ASCII.GetString(vb, pStart, pnLen);
                        if (pname == targetName && halg == "sha256" && sLen == 32 && dLen == 32)
                        {
                            imgSizeOff = body;
                            imgSize = isz;
                            saltOff = pStart + pnLen;
                            salt = new byte[32];
                            Array.Copy(vb, saltOff, salt, 0, 32);
                            digOff = saltOff + 32;
                            dig = new byte[32];
                            Array.Copy(vb, digOff, dig, 0, 32);
                            return true;
                        }
                    }
                }
                off += 16 + nbytes;
            }
            return false;
        }

        private static byte[] ComputeSaltedSha256(byte[] salt, byte[] imageBytes, ulong imgSize)
        {
            using (var sha = SHA256.Create())
            {
                sha.TransformBlock(salt, 0, salt.Length, null, 0);
                sha.TransformFinalBlock(imageBytes, 0, (int)imgSize);
                return sha.Hash;
            }
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static byte[] ResignVbmetaSystem(byte[] origVbmetaSys, ulong targetRI, byte[] devPvmfwBytes, byte[] devVbmetaSysBytes,
            out bool pvmfwUpdated, out string detailMsg)
        {
            pvmfwUpdated = false;
            if (origVbmetaSys == null || origVbmetaSys.Length < 4096 || Encoding.ASCII.GetString(origVbmetaSys, 0, 4) != "AVB0")
                throw new Exception("원본 vbmeta_system_a.img 헤더가 올바르지 않습니다.");

            byte[] data = (byte[])origVbmetaSys.Clone();
            int authSz = (int)ReadU64BE(data, 12);
            int auxSz = (int)ReadU64BE(data, 20);
            uint alg = ReadU32BE(data, 28);
            int hashOff = (int)ReadU64BE(data, 32);
            int hashSz = (int)ReadU64BE(data, 40);
            int sigOff = (int)ReadU64BE(data, 48);
            int sigSz = (int)ReadU64BE(data, 56);

            if (alg != 1 || hashSz != 32 || sigSz != 256 || 256 + authSz + auxSz > data.Length)
                throw new Exception("vbmeta_system_a.img 알고리즘/크기 규격이 예상(SHA256_RSA2048)과 다릅니다.");

            // Check & update pvmfw HashDescriptor if device pvmfw_a differs from stock 025
            if (devPvmfwBytes != null && devPvmfwBytes.Length > 0)
            {
                int dstImgSzOff, dstSaltOff, dstDigOff;
                ulong dstImgSz;
                byte[] dstSalt, dstDig;
                if (!TryFindHashDescriptorInVbmeta(data, 0, "pvmfw", out dstImgSzOff, out dstImgSz, out dstSaltOff, out dstSalt, out dstDigOff, out dstDig))
                    throw new Exception("원본 vbmeta_system_a.img에서 pvmfw 디스크립터를 찾지 못했습니다.");

                bool matchesOrig = ((ulong)devPvmfwBytes.Length >= dstImgSz) &&
                                   BytesEqual(ComputeSaltedSha256(dstSalt, devPvmfwBytes, dstImgSz), dstDig);
                if (!matchesOrig)
                {
                    ulong newImgSz = 0;
                    byte[] newSalt = null;
                    byte[] newDig = null;
                    string srcMethod = null;

                    // Priority 1: Extract from device pvmfw_a's own AVBf footer VBMeta
                    ulong pfOrigSz, pfVbOff, pfVbSz;
                    if (TryParseAvbFooter(devPvmfwBytes, out pfOrigSz, out pfVbOff, out pfVbSz) &&
                        pfVbOff + pfVbSz <= (ulong)devPvmfwBytes.Length)
                    {
                        int tmp1, tmp2, tmp3;
                        ulong exSz; byte[] exSalt, exDig;
                        if (TryFindHashDescriptorInVbmeta(devPvmfwBytes, (int)pfVbOff, "pvmfw", out tmp1, out exSz, out tmp2, out exSalt, out tmp3, out exDig) &&
                            exSz <= (ulong)devPvmfwBytes.Length &&
                            BytesEqual(ComputeSaltedSha256(exSalt, devPvmfwBytes, exSz), exDig))
                        {
                            newImgSz = exSz; newSalt = exSalt; newDig = exDig; srcMethod = "pvmfw_a AVBf";
                        }
                    }

                    // Priority 2: Extract from device dev-vbmeta-sys.bin
                    if (newDig == null && devVbmetaSysBytes != null)
                    {
                        int tmp1, tmp2, tmp3;
                        ulong exSz; byte[] exSalt, exDig;
                        if (TryFindHashDescriptorInVbmeta(devVbmetaSysBytes, 0, "pvmfw", out tmp1, out exSz, out tmp2, out exSalt, out tmp3, out exDig) &&
                            exSz <= (ulong)devPvmfwBytes.Length &&
                            BytesEqual(ComputeSaltedSha256(exSalt, devPvmfwBytes, exSz), exDig))
                        {
                            newImgSz = exSz; newSalt = exSalt; newDig = exDig; srcMethod = "device vbmeta_system_a";
                        }
                    }

                    // Priority 3: Compute directly using AVBf orig_image_size + existing 32-byte salt
                    if (newDig == null && TryParseAvbFooter(devPvmfwBytes, out pfOrigSz, out pfVbOff, out pfVbSz) &&
                        pfOrigSz > 0 && pfOrigSz <= (ulong)(devPvmfwBytes.Length - 64))
                    {
                        newImgSz = pfOrigSz;
                        newSalt = dstSalt;
                        newDig = ComputeSaltedSha256(newSalt, devPvmfwBytes, newImgSz);
                        srcMethod = "computed from AVBf size";
                    }

                    if (newDig == null)
                        throw new Exception("기기의 pvmfw_a에서 유효한 AVB 해시 정보를 추출하지 못했습니다. 안전을 위해 설치를 중단합니다.");

                    WriteU64BE(data, dstImgSzOff, newImgSz);
                    Array.Copy(newSalt, 0, data, dstSaltOff, 32);
                    Array.Copy(newDig, 0, data, dstDigOff, 32);
                    pvmfwUpdated = true;
                    detailMsg = string.Format("RI={0}, pvmfw 자동 맞춤({1}, size={2})", targetRI, srcMethod, newImgSz);
                }
                else
                {
                    detailMsg = string.Format("RI={0}, pvmfw v2.0 A17 기준 일치", targetRI);
                }
            }
            else
            {
                detailMsg = string.Format("RI={0}", targetRI);
            }

            // Set target rollback_index (offset 112..119 big-endian)
            WriteU64BE(data, 112, targetRI);

            // Compute hash & RSA-2048 PKCS#1 v1.5 SHA-256 signature over (Header[0..256] || AuxBlock)
            byte[] toSign = new byte[256 + auxSz];
            Array.Copy(data, 0, toSign, 0, 256);
            Array.Copy(data, 256 + authSz, toSign, 256, auxSz);

            byte[] hash;
            using (var sha = SHA256.Create())
                hash = sha.ComputeHash(toSign);
            Array.Copy(hash, 0, data, 256 + hashOff, 32);

            byte[] sig;
            using (var rsa = new RSACryptoServiceProvider(2048))
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(AospTestKeyRsa2048Xml);
                sig = rsa.SignData(toSign, CryptoConfig.MapNameToOID("SHA256"));
                if (sig.Length != 256 || !rsa.VerifyData(toSign, CryptoConfig.MapNameToOID("SHA256"), sig))
                    throw new Exception("vbmeta_system_a RSA-2048 재서명 자체 검증에 실패했습니다.");
            }
            Array.Copy(sig, 0, data, 256 + sigOff, 256);
            return data;
        }

        public static byte[] ResignChainedVbmetaRsa4096(byte[] origVbBytes, ulong targetRI, string expectedPartName)
        {
            if (origVbBytes == null || origVbBytes.Length < 256 || Encoding.ASCII.GetString(origVbBytes, 0, 4) != "AVB0")
                throw new Exception(expectedPartName + " VBMeta 헤더(AVB0)가 올바르지 않습니다.");

            byte[] data = (byte[])origVbBytes.Clone();
            int authSz = (int)ReadU64BE(data, 12);
            int auxSz = (int)ReadU64BE(data, 20);
            uint alg = ReadU32BE(data, 28);
            int hashOff = (int)ReadU64BE(data, 32);
            int hashSz = (int)ReadU64BE(data, 40);
            int sigOff = (int)ReadU64BE(data, 48);
            int sigSz = (int)ReadU64BE(data, 56);

            if (alg != 2 || hashSz != 32 || sigSz != 512 || 256 + authSz + auxSz > data.Length)
                throw new Exception(expectedPartName + " VBMeta 알고리즘/크기 규격이 예상(SHA256_RSA4096)과 다릅니다.");

            int d1, d2, d3;
            ulong dSz;
            byte[] dSalt, dDig;
            if (!TryFindHashDescriptorInVbmeta(data, 0, expectedPartName, out d1, out dSz, out d2, out dSalt, out d3, out dDig))
                throw new Exception(expectedPartName + " VBMeta 내부에서 HashDescriptor(" + expectedPartName + ")를 찾지 못했습니다.");

            // Update rollback_index (offset 112..119 big-endian) without touching kernel/ramdisk hash descriptor
            WriteU64BE(data, 112, targetRI);

            byte[] toSign = new byte[256 + auxSz];
            Array.Copy(data, 0, toSign, 0, 256);
            Array.Copy(data, 256 + authSz, toSign, 256, auxSz);

            byte[] hash;
            using (var sha = SHA256.Create())
                hash = sha.ComputeHash(toSign);
            Array.Copy(hash, 0, data, 256 + hashOff, 32);

            byte[] sig;
            using (var rsa = new RSACryptoServiceProvider(4096))
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(AospTestKeyRsa4096Xml);
                sig = rsa.SignData(toSign, CryptoConfig.MapNameToOID("SHA256"));
                if (sig.Length != 512 || !rsa.VerifyData(toSign, CryptoConfig.MapNameToOID("SHA256"), sig))
                    throw new Exception(expectedPartName + " RSA-4096 재서명 자체 검증에 실패했습니다.");
            }
            Array.Copy(sig, 0, data, 256 + sigOff, 512);
            return data;
        }

        public static void ResignFooterPartitionFileRsa4096(string srcImgPath, string dstImgPath, ulong targetRI, string expectedPartName,
            bool dryRunOnly, out string detailMsg)
        {
            if (!File.Exists(srcImgPath))
                throw new Exception("원본 이미지 파일이 없습니다: " + srcImgPath);

            long fileLen = new FileInfo(srcImgPath).Length;
            if (fileLen < 4096)
                throw new Exception("이미지 크기가 너무 작습니다: " + srcImgPath);

            byte[] tail = new byte[64];
            ulong origImgSz, vbOff, vbSz;
            byte[] vbBytes;
            using (var fs = new FileStream(srcImgPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                fs.Seek(fileLen - 64, SeekOrigin.Begin);
                if (fs.Read(tail, 0, 64) != 64)
                    throw new Exception(expectedPartName + " AVBf 푸터를 읽지 못했습니다.");
                if (!TryParseAvbFooter(tail, out origImgSz, out vbOff, out vbSz))
                    throw new Exception(expectedPartName + " 이미지에서 유효한 AVBf 푸터를 찾지 못했습니다.");
                if (vbSz > 65536UL || vbOff + vbSz > (ulong)(fileLen - 64))
                    throw new Exception(expectedPartName + " AVBf VBMeta 범위가 비정상입니다.");

                vbBytes = new byte[(int)vbSz];
                fs.Seek((long)vbOff, SeekOrigin.Begin);
                int got = 0;
                while (got < vbBytes.Length)
                {
                    int n = fs.Read(vbBytes, got, vbBytes.Length - got);
                    if (n <= 0) throw new Exception(expectedPartName + " VBMeta 블록 읽기에 실패했습니다.");
                    got += n;
                }
            }

            byte[] resignedVb = ResignChainedVbmetaRsa4096(vbBytes, targetRI, expectedPartName);

            if (!dryRunOnly)
            {
                File.Copy(srcImgPath, dstImgPath, true);
                using (var fs = new FileStream(dstImgPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    fs.Seek((long)vbOff, SeekOrigin.Begin);
                    fs.Write(resignedVb, 0, resignedVb.Length);
                    fs.Flush();

                    // Re-read rollback_index from written file to guarantee integrity
                    byte[] verifyHdr = new byte[128];
                    fs.Seek((long)vbOff, SeekOrigin.Begin);
                    if (fs.Read(verifyHdr, 0, 128) != 128 || ReadRollbackIndex(verifyHdr, 0) != targetRI)
                        throw new Exception(expectedPartName + " 재서명 파일 기록 확인에 실패했습니다.");
                }
            }

            detailMsg = string.Format("{0}_a RI={1} (RSA-4096 맞춤)", expectedPartName, targetRI);
        }
    }

    internal sealed class ProgramItem
    {
        public string Filename;
        public long NumSectors;
        public int Lun;
        public long StartSector;
    }

    internal sealed class GptEntry
    {
        public long First;
        public long Last;
        public ulong Attr;
    }

    public sealed class MainForm : Form
    {
        // Expected TB710FU ZUI 17.5.04.025 pvmfw digest (verified on PRC & ROW)
        private const string ExpectedPvmfwHex = "5ffd1da05a22aa1b30179101fcaef23ad24df3e79f0407026a67ad809a445353";

        private string _baseDir;
        private string _romDir;
        private CancellationTokenSource _cts;
        private bool _busy;

        // Palette
        private static readonly Color BgMain = Color.FromArgb(245, 247, 251);
        private static readonly Color BgCard = Color.White;
        private static readonly Color BorderCol = Color.FromArgb(220, 226, 236);
        private static readonly Color PrimaryBlue = Color.FromArgb(24, 100, 214);
        private static readonly Color PrimaryHover = Color.FromArgb(18, 82, 184);
        private static readonly Color SuccessGreen = Color.FromArgb(22, 138, 72);
        private static readonly Color WarnAmber = Color.FromArgb(196, 114, 12);
        private static readonly Color DangerRed = Color.FromArgb(198, 40, 40);
        private static readonly Color TextMain = Color.FromArgb(28, 34, 46);
        private static readonly Color TextSub = Color.FromArgb(95, 106, 124);

        // Header controls
        private Label _lblRomPath;
        private Label _lblPathWarn;
        private Label _lblAdbStatus;
        private Label _lblEdlStatus;
        private Button _btnRefresh;
        private Button _btnPickRom;

        // Tabs
        private TabControl _tabs;

        // Tab 1: Diagnostics
        private TextBox _txtDiagSummary;
        private Button _btnDiagAdb;
        private Button _btnCheckEdlOnly;
        private Button _btnInstallDriver;
        private Button _btnRebootEdl;

        // Tab 2: Backup & Restore
        private TextBox _txtBackupDir;
        private CheckBox _chkBkMedia;
        private CheckBox _chkBkDocs;
        private CheckBox _chkBkApks;
        private CheckBox _chkBkSettings;
        private Button _btnStartBackup;
        private Button _btnStartRestore;

        // Tab 3: Flash
        private RadioButton _rbPrc;
        private RadioButton _rbRow;
        private RadioButton _rbWipe;
        private RadioButton _rbNoWipe;
        private RadioButton _rbNoRoot;
        private RadioButton _rbKsu;
        private Button _btnVerifyFiles;
        private Button _btnStartFlash;

        // Tab 4: Optional Root Helper
        private Button _btnInstallKsuApk;
        private Button _btnPushRootMods;
        private Button _btnRebootNormal;

        // Bottom status & log
        private ProgressBar _progress;
        private Label _lblStatus;
        private Button _btnCancel;
        private Button _btnSaveLog;
        private TextBox _txtLog;

        public MainForm()
        {
            _baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            _romDir = DetectRomDirectory(_baseDir);

            Text = "TB710FU One UI 9.0 통합 설치·백업·복원 도구 v2.2.1 (Android 17)";
            Size = new Size(980, 760);
            MinimumSize = new Size(900, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgMain;
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular);
            ForeColor = TextMain;

            BuildUi();
            Shown += async (s, e) =>
            {
                CheckPathWarning();
                await RefreshConnectionStatusAsync();
            };
        }

        private string DetectRomDirectory(string startDir)
        {
            if (File.Exists(Path.Combine(startDir, "rawprogram-tb710-oneui9.xml")) &&
                Directory.Exists(Path.Combine(startDir, "images")))
                return startDir;

            try
            {
                foreach (var sub in Directory.GetDirectories(startDir))
                {
                    if (File.Exists(Path.Combine(sub, "rawprogram-tb710-oneui9.xml")) &&
                        Directory.Exists(Path.Combine(sub, "images")))
                        return sub;
                }
            }
            catch { }
            return startDir;
        }

        private void BuildUi()
        {
            // --- Top Header Panel ---
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 112,
                BackColor = BgCard,
                Padding = new Padding(18, 12, 18, 10)
            };
            header.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCol))
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var lblTitle = new Label
            {
                Text = "TB710FU One UI 9.0 (Android 17) 통합 설치 · 백업 · 복원 도구",
                Font = new Font("Malgun Gothic", 13.5f, FontStyle.Bold),
                ForeColor = PrimaryBlue,
                Location = new Point(18, 10),
                AutoSize = true
            };
            var lblSub = new Label
            {
                Text = "레노버 샤오신패드 프로 GT 11.1 / Yoga Tab (PRC·ROW 공용) | 얼굴 인식·무선 DeX·돌비·갤러리 AI·펜·보안 폴더 완비",
                Font = new Font("Malgun Gothic", 8.8f),
                ForeColor = TextSub,
                Location = new Point(20, 38),
                AutoSize = true
            };

            _lblRomPath = new Label
            {
                Text = "롬 폴더: " + _romDir,
                Location = new Point(20, 62),
                Size = new Size(560, 20),
                ForeColor = TextMain,
                AutoEllipsis = true
            };
            _btnPickRom = MakeSecondaryButton("폴더 변경", 84, 26);
            _btnPickRom.Location = new Point(588, 58);
            _btnPickRom.Click += (s, e) => PickRomFolder();

            _lblAdbStatus = new Label
            {
                Text = "ADB: 확인 중...",
                Location = new Point(688, 14),
                Size = new Size(165, 22),
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                ForeColor = TextSub
            };
            _lblEdlStatus = new Label
            {
                Text = "9008(EDL): 확인 중...",
                Location = new Point(688, 38),
                Size = new Size(165, 22),
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                ForeColor = TextSub
            };
            _btnRefresh = MakeSecondaryButton("연결 새로고침", 98, 28);
            _btnRefresh.Location = new Point(856, 20);
            _btnRefresh.Click += async (s, e) => await RefreshConnectionStatusAsync();

            _lblPathWarn = new Label
            {
                Location = new Point(20, 86),
                Size = new Size(920, 20),
                Font = new Font("Malgun Gothic", 8.8f, FontStyle.Bold),
                ForeColor = DangerRed,
                Visible = false
            };

            header.Controls.AddRange(new Control[] { lblTitle, lblSub, _lblRomPath, _btnPickRom, _lblAdbStatus, _lblEdlStatus, _btnRefresh, _lblPathWarn });

            // --- Bottom Progress + Log Panel ---
            var bottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 205,
                BackColor = BgCard,
                Padding = new Padding(14, 8, 14, 10)
            };
            bottom.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCol))
                    e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
            };

            _lblStatus = new Label
            {
                Text = "준비 완료 — 먼저 [① 기기 진단 & 준비] 또는 [③ 원클릭 롬 설치] 탭을 이용해 주세요.",
                Location = new Point(16, 8),
                Size = new Size(710, 22),
                Font = new Font("Malgun Gothic", 9.2f, FontStyle.Bold),
                ForeColor = TextMain
            };
            _btnCancel = MakeSecondaryButton("작업 중단", 86, 26);
            _btnCancel.Location = new Point(764, 5);
            _btnCancel.Enabled = false;
            _btnCancel.Click += (s, e) =>
            {
                if (_cts != null && !_cts.IsCancellationRequested)
                {
                    AppendLog("[사용자 요청] 안전하게 작업 중단을 요청했습니다...");
                    _cts.Cancel();
                }
            };
            _btnSaveLog = MakeSecondaryButton("로그 저장", 86, 26);
            _btnSaveLog.Location = new Point(858, 5);
            _btnSaveLog.Click += (s, e) => SaveLogToFile();

            _progress = new ProgressBar
            {
                Location = new Point(16, 36),
                Size = new Size(928, 14),
                Style = ProgressBarStyle.Continuous
            };

            _txtLog = new TextBox
            {
                Location = new Point(16, 56),
                Size = new Size(928, 138),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(24, 28, 36),
                ForeColor = Color.FromArgb(228, 236, 245),
                Font = new Font("Consolas", 9f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            bottom.Controls.AddRange(new Control[] { _lblStatus, _btnCancel, _btnSaveLog, _progress, _txtLog });

            // --- Center TabControl ---
            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(14, 7),
                Font = new Font("Malgun Gothic", 9.8f, FontStyle.Bold)
            };

            _tabs.TabPages.Add(BuildTabDiagnostics());
            _tabs.TabPages.Add(BuildTabBackup());
            _tabs.TabPages.Add(BuildTabFlash());
            _tabs.TabPages.Add(BuildTabRootHelper());

            Controls.Add(_tabs);
            Controls.Add(bottom);
            Controls.Add(header);
        }

        private TabPage BuildTabDiagnostics()
        {
            var page = new TabPage("① 기기 진단 & 준비") { BackColor = BgMain, Padding = new Padding(14) };

            var cardActions = MakeCard("1. 연결 및 사전 안전 진단 (기기에 아무것도 쓰지 않음)", 14, 12, 918, 118);

            _btnDiagAdb = MakePrimaryButton("★ 기기 자동 진단 (ADB)", 210, 40);
            _btnDiagAdb.Location = new Point(18, 36);
            _btnDiagAdb.Click += async (s, e) => await RunGuardedAsync("ADB 기기 자동 진단", RunAdbDiagnosticsAsync);

            _btnCheckEdlOnly = MakeSecondaryButton("9008(EDL) 안전 검사만 실행", 210, 40);
            _btnCheckEdlOnly.Location = new Point(242, 36);
            _btnCheckEdlOnly.Click += async (s, e) => await RunGuardedAsync("EDL 사전 안전 검사", ct => RunEdlFlashAsync(true, ct));

            _btnInstallDriver = MakeSecondaryButton("Qualcomm 9008 드라이버 설치", 220, 40);
            _btnInstallDriver.Location = new Point(466, 36);
            _btnInstallDriver.Click += async (s, e) => await RunGuardedAsync("9008 드라이버 설치", InstallEdlDriverAsync);

            _btnRebootEdl = MakeSecondaryButton("ADB로 9008(EDL) 모드 진입", 200, 40);
            _btnRebootEdl.Location = new Point(700, 36);
            _btnRebootEdl.Click += async (s, e) => await RunGuardedAsync("9008 모드 진입", RebootToEdlAsync);

            var lblTip = new Label
            {
                Text = "※ USB 디버깅이 꺼져 있거나 태블릿이 켜지지 않을 때 수동 9008 진입: 전원 완전히 끄기 → 볼륨(+)(볼륨 위) 버튼만 꾹 누른 채 PC에 USB 케이블 연결",
                Location = new Point(18, 86),
                Size = new Size(884, 20),
                Font = new Font("Malgun Gothic", 8.6f),
                ForeColor = TextSub
            };
            cardActions.Controls.AddRange(new Control[] { _btnDiagAdb, _btnCheckEdlOnly, _btnInstallDriver, _btnRebootEdl, lblTip });

            var cardResult = MakeCard("2. 진단 결과 및 권장 안내", 14, 142, 918, 224);
            _txtDiagSummary = new TextBox
            {
                Location = new Point(16, 32),
                Size = new Size(884, 176),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(250, 252, 255),
                Font = new Font("Malgun Gothic", 9.3f),
                Text =
                    "여기에 태블릿 진단 결과가 알기 쉽게 표시됩니다.\r\n\r\n" +
                    "• 처음 설치하시는 분 (순정 ZUI / 타 롬에서 이동):\r\n" +
                    "  1) [② 백업 & 복원] 탭에서 사진·문서·앱을 백업하세요.\r\n" +
                    "  2) 처음 쓰는 PC라면 위 [Qualcomm 9008 드라이버 설치]를 1회 실행하세요.\r\n" +
                    "  3) [③ 원클릭 롬 설치] 탭에서 기기 지역(PRC/ROW)을 고르고 [최초 설치 - 자동 초기화]로 설치하세요.\r\n\r\n" +
                    "• 주의: 설치 중 다른 ADB 프로그램(LTBox, scrcpy 등)은 모두 닫아 주세요."
            };
            cardResult.Controls.Add(_txtDiagSummary);

            page.Controls.AddRange(new Control[] { cardActions, cardResult });
            return page;
        }

        private TabPage BuildTabBackup()
        {
            var page = new TabPage("② 백업 & 복원") { BackColor = BgMain, Padding = new Padding(14) };

            var cardPath = MakeCard("1. 백업 저장 / 복원 폴더", 14, 12, 918, 78);
            var defaultBk = Path.Combine(_romDir, "BACKUPS");
            _txtBackupDir = new TextBox
            {
                Text = defaultBk,
                Location = new Point(18, 34),
                Size = new Size(760, 26),
                Font = new Font("Malgun Gothic", 9.2f)
            };
            var btnPickBk = MakeSecondaryButton("폴더 선택", 112, 28);
            btnPickBk.Location = new Point(788, 32);
            btnPickBk.Click += (s, e) =>
            {
                using (var dlg = new FolderBrowserDialog { Description = "백업 저장 또는 복원할 폴더를 선택하세요", SelectedPath = Directory.Exists(_txtBackupDir.Text) ? _txtBackupDir.Text : _romDir })
                {
                    if (dlg.ShowDialog() == DialogResult.OK)
                        _txtBackupDir.Text = dlg.SelectedPath;
                }
            };
            cardPath.Controls.AddRange(new Control[] { _txtBackupDir, btnPickBk });

            var cardOpts = MakeCard("2. 백업 항목 선택 (ADB 유선 연결 필요 · 루팅 불필요)", 14, 102, 918, 146);
            _chkBkMedia = new CheckBox { Text = "사진 · 동영상 · 음악 폴더 (DCIM, Pictures, Movies, Music)", Checked = true, Location = new Point(20, 34), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };
            _chkBkDocs = new CheckBox { Text = "문서 · 다운로드 폴더 (Download, Documents)", Checked = true, Location = new Point(20, 62), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };
            _chkBkApks = new CheckBox { Text = "설치된 사용자 앱 APK 파일 백업 (복원 시 자동 재설치 지원)", Checked = true, Location = new Point(20, 90), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };
            _chkBkSettings = new CheckBox { Text = "현재 앱 목록 · 시스템 설정 참고 기록 저장 (backup_info.txt)", Checked = true, Location = new Point(20, 116), Size = new Size(520, 24), Font = new Font("Malgun Gothic", 9.3f) };

            var lblNote = new Label
            {
                Text = "※ 안내:\r\n• 안드로이드 보안 정책상 은행 앱 로그인 정보·공동인증서·메신저 대화 내용은\r\n  앱 자체 백업(삼성 스마트 스위치 / 카카오톡 백업 / 인증서 재발급 등)을\r\n  함께 사용해 주세요.\r\n• 백업 시 선택한 폴더 아래에 날짜별 폴더(TB710FU_YYYYMMDD_HHMMSS)가\r\n  자동 생성됩니다. 복원할 때는 그 날짜 폴더를 선택해 주세요.",
                Location = new Point(548, 30),
                Size = new Size(354, 108),
                Font = new Font("Malgun Gothic", 8.5f),
                ForeColor = TextSub
            };
            cardOpts.Controls.AddRange(new Control[] { _chkBkMedia, _chkBkDocs, _chkBkApks, _chkBkSettings, lblNote });

            var cardRun = MakeCard("3. 실행", 14, 260, 918, 106);
            _btnStartBackup = MakePrimaryButton("태블릿 → PC 백업 시작", 260, 46);
            _btnStartBackup.Location = new Point(18, 38);
            _btnStartBackup.Click += async (s, e) => await RunGuardedAsync("태블릿 백업", RunBackupAsync);

            _btnStartRestore = MakeSecondaryButton("PC 백업 폴더 → 태블릿 복원 시작", 280, 46);
            _btnStartRestore.Location = new Point(296, 38);
            _btnStartRestore.Click += async (s, e) => await RunGuardedAsync("태블릿 복원", RunRestoreAsync);

            cardRun.Controls.AddRange(new Control[] { _btnStartBackup, _btnStartRestore });

            page.Controls.AddRange(new Control[] { cardPath, cardOpts, cardRun });
            return page;
        }

        private TabPage BuildTabFlash()
        {
            var page = new TabPage("③ 원클릭 롬 설치 (EDL 9008)") { BackColor = BgMain, Padding = new Padding(14) };

            var cardRegion = MakeCard("1. 기기 하드웨어 지역", 14, 12, 294, 128);
            _rbPrc = new RadioButton { Text = "중국 내수판 (PRC) — 기본", Checked = true, Location = new Point(18, 38), Size = new Size(258, 26), Font = new Font("Malgun Gothic", 9.4f, FontStyle.Bold) };
            _rbRow = new RadioButton { Text = "글로벌 정발판 (ROW)", Checked = false, Location = new Point(18, 70), Size = new Size(258, 26), Font = new Font("Malgun Gothic", 9.4f) };
            var lblRegNote = new Label { Text = "※ 샤오신패드 프로 GT 11.1은 PRC 선택", Location = new Point(18, 100), Size = new Size(260, 20), Font = new Font("Malgun Gothic", 8.2f), ForeColor = TextSub };
            cardRegion.Controls.AddRange(new Control[] { _rbPrc, _rbRow, lblRegNote });

            var cardWipe = MakeCard("2. 설치 방식", 322, 12, 296, 128);
            _rbWipe = new RadioButton { Text = "최초 설치 — 자동 초기화 (WIPE)", Checked = true, Location = new Point(18, 38), Size = new Size(264, 26), Font = new Font("Malgun Gothic", 9.4f, FontStyle.Bold) };
            _rbNoWipe = new RadioButton { Text = "업그레이드 — 데이터 유지 (NO-WIPE)", Checked = false, Location = new Point(18, 70), Size = new Size(264, 26), Font = new Font("Malgun Gothic", 9.4f) };
            var lblWipeNote = new Label { Text = "※ 순정 ZUI 및 v1.x에서 처음 설치 시 반드시 초기화!", Location = new Point(18, 100), Size = new Size(268, 20), Font = new Font("Malgun Gothic", 8.2f), ForeColor = WarnAmber };
            cardWipe.Controls.AddRange(new Control[] { _rbWipe, _rbNoWipe, lblWipeNote });

            var cardRoot = MakeCard("3. 루팅 여부 (둘 다 잠금 Green 부팅)", 632, 12, 300, 128);
            _rbNoRoot = new RadioButton { Text = "순정 (비루팅) — 일반 사용자 추천!", Checked = true, Location = new Point(18, 38), Size = new Size(270, 26), Font = new Font("Malgun Gothic", 9.4f, FontStyle.Bold) };
            _rbKsu = new RadioButton { Text = "KernelSU Next v3.4.2 루팅 포함", Checked = false, Location = new Point(18, 70), Size = new Size(270, 26), Font = new Font("Malgun Gothic", 9.4f) };
            var lblRootNote = new Label { Text = "※ 비루팅 기본 구글 3/3 STRONG 인증 + L1 100% 통과!", Location = new Point(18, 100), Size = new Size(274, 20), Font = new Font("Malgun Gothic", 8.2f), ForeColor = SuccessGreen };
            cardRoot.Controls.AddRange(new Control[] { _rbNoRoot, _rbKsu, lblRootNote });

            var cardInfo = MakeCard("본체 영구 내장 기능 안내 (별도 모듈 설치·재설정 불필요)", 14, 152, 918, 108);
            var lblInfo = new Label
            {
                Text =
                    "• Android 17 순정 베이스: 비루팅 구글 3/3 STRONG · Play 프로텍트 기기인증 · Widevine L1 · Google Play 시스템 업데이트 정상!\r\n" +
                    "• 돌비 4스피커/회전 · 갤러리 AI · 세컨드 스크린 · 펜(AP602U/AP501U) · 정품 키보드(6271) · 자동 전원 켜기/끄기 · 보안폴더 완비\r\n" +
                    "• 안전장치 v2.2.1: SHA-256 검증 → 정식키 ABL(445/470+) 사전 차단 → 4종 롤백(boot/vbmeta_system 등) 자동 맞춤 서명 → 16파티션 재검사!",
                Location = new Point(18, 30),
                Size = new Size(884, 68),
                Font = new Font("Malgun Gothic", 8.9f),
                ForeColor = TextMain
            };
            cardInfo.Controls.Add(lblInfo);

            var cardExec = MakeCard("4. 설치 실행 (약 8~10분 소요 · 진행 중 절대 케이블 분리 금지!)", 14, 270, 918, 96);
            _btnVerifyFiles = MakeSecondaryButton("파일 무결성 검사 (SHA-256)", 230, 46);
            _btnVerifyFiles.Location = new Point(18, 34);
            _btnVerifyFiles.Click += async (s, e) => await RunGuardedAsync("이미지 무결성 검사", RunVerifyFilesOnlyAsync);

            _btnStartFlash = MakePrimaryButton("★ 원클릭 롬 설치 시작 (9008 EDL)", 340, 46);
            _btnStartFlash.Location = new Point(268, 34);
            _btnStartFlash.Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold);
            _btnStartFlash.Click += async (s, e) => await RunGuardedAsync("원클릭 롬 설치", ct => RunEdlFlashAsync(false, ct));

            var lblSafe = new Label
            {
                Text = "먼저 [설치 시작]을 눌러 1단계 파일 검사 후,\r\n'2단계' 문구가 뜰 때 9008 모드로 연결해 주세요.",
                Location = new Point(626, 36),
                Size = new Size(280, 44),
                Font = new Font("Malgun Gothic", 8.4f),
                ForeColor = TextSub
            };
            cardExec.Controls.AddRange(new Control[] { _btnVerifyFiles, _btnStartFlash, lblSafe });

            page.Controls.AddRange(new Control[] { cardRegion, cardWipe, cardRoot, cardInfo, cardExec });
            return page;
        }

        private TabPage BuildTabRootHelper()
        {
            var page = new TabPage("④ 루트 보조 & 주의사항") { BackColor = BgMain, Padding = new Padding(14) };

            var cardOpt = MakeCard("KernelSU Next 루팅 선택자용 도우미 (순정 비루팅 사용자는 필요 없음)", 14, 12, 918, 134);
            _btnInstallKsuApk = MakePrimaryButton("KernelSU Next 관리 앱 설치 (ADB)", 260, 42);
            _btnInstallKsuApk.Location = new Point(18, 36);
            _btnInstallKsuApk.Click += async (s, e) => await RunGuardedAsync("KernelSU Next 앱 설치", InstallKsuApkAsync);

            _btnPushRootMods = MakeSecondaryButton("선택 모듈 태블릿 Download로 전송", 270, 42);
            _btnPushRootMods.Location = new Point(296, 36);
            _btnPushRootMods.Click += async (s, e) => await RunGuardedAsync("선택 모듈 전송", PushOptionalRootModulesAsync);

            _btnRebootNormal = MakeSecondaryButton("태블릿 재부팅 (ADB)", 180, 42);
            _btnRebootNormal.Location = new Point(584, 36);
            _btnRebootNormal.Click += async (s, e) => await RunGuardedAsync("기기 재부팅", RebootNormalAsync);

            var lblOptDesc = new Label
            {
                Text = "※ 전송되는 선택 모듈: ReZygisk v1.0.0, AlwaysStrong v1.0.6.1 (루팅 환경에서 구글 Play Integrity / 은행 앱 은닉이 필요할 때만 KernelSU Next 앱의 '모듈 → 설치'에서 설치하세요.)",
                Location = new Point(18, 92),
                Size = new Size(884, 32),
                Font = new Font("Malgun Gothic", 8.6f),
                ForeColor = TextSub
            };
            cardOpt.Controls.AddRange(new Control[] { _btnInstallKsuApk, _btnPushRootMods, _btnRebootNormal, lblOptDesc });

            var cardWarn = MakeCard("필수 주의사항 (부팅 보호 · 실사용 팁)", 14, 158, 918, 208);
            var lblWarn = new Label
            {
                Text =
                    "1. [절대 금지] KernelSU Next 앱 홈 화면의 '직접 설치 (Direct Install)' 버튼은 절대 누르지 마세요!\r\n" +
                    "   → 부트로더가 잠긴 상태에서 부팅 이미지가 서명 없이 덮어써져 부팅이 막힐 수 있습니다.\r\n\r\n" +
                    "2. [절대 금지] 설정의 '소프트웨어 업데이트 (One UI OS 본체 업데이트)'는 실행하지 마세요.\r\n" +
                    "   → 참고: 'Google Play 시스템 업데이트'는 v2.0에서 정상 업데이트되며, 삼성 '보안 정책 업데이트' 실패 표시는 정상입니다.\r\n\r\n" +
                    "3. [은행 앱 사용 팁] PC 연결 작업이 끝난 뒤에는 태블릿 [설정 → 개발자 옵션]에서 USB 디버깅 및 무선 디버깅을 꺼주세요.\r\n" +
                    "   → 와이파이 전용 태블릿에서는 은행 앱 본인확인(유심 자동 읽기) 대신 '공동인증서/금융인증서 가져오기'로 로그인하면 정상 작동합니다.\r\n\r\n" +
                    "4. [순정 ZUI 복구] 언제든 레노버 공식 RSA(Software Fix) 도구로 정식 순정 롬으로 되돌릴 수 있습니다.",
                Location = new Point(18, 32),
                Size = new Size(884, 166),
                Font = new Font("Malgun Gothic", 9f),
                ForeColor = TextMain
            };
            cardWarn.Controls.Add(lblWarn);

            page.Controls.AddRange(new Control[] { cardOpt, cardWarn });
            return page;
        }

        private GroupBox MakeCard(string title, int x, int y, int w, int h)
        {
            return new GroupBox
            {
                Text = "  " + title + "  ",
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = BgCard,
                ForeColor = TextMain,
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold)
            };
        }

        private Button MakePrimaryButton(string text, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = PrimaryBlue,
                ForeColor = Color.White,
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = PrimaryHover;
            return b;
        }

        private Button MakeSecondaryButton(string text, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(238, 242, 249),
                ForeColor = TextMain,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = BorderCol;
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void PickRomFolder()
        {
            using (var dlg = new FolderBrowserDialog { Description = "TB710FU One UI 9 롬 폴더(rawprogram-tb710-oneui9.xml 포함)를 선택하세요", SelectedPath = _romDir })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    _romDir = dlg.SelectedPath;
                    _lblRomPath.Text = "롬 폴더: " + _romDir;
                    _txtBackupDir.Text = Path.Combine(_romDir, "BACKUPS");
                    CheckPathWarning();
                }
            }
        }

        private void CheckPathWarning()
        {
            bool hasNonAsciiOrSpace = _romDir.Any(c => c > 127 || c == ' ');
            bool hasRomXml = File.Exists(Path.Combine(_romDir, "rawprogram-tb710-oneui9.xml"));
            if (!hasRomXml)
            {
                _lblPathWarn.Text = "⚠ 현재 폴더에 rawprogram-tb710-oneui9.xml 파일이 없습니다. [폴더 변경]으로 압축을 푼 롬 폴더를 지정해 주세요.";
                _lblPathWarn.Visible = true;
            }
            else if (hasNonAsciiOrSpace)
            {
                _lblPathWarn.Text = "⚠ 경로에 한글 또는 띄어쓰기가 포함되어 있습니다! EDL 설치 오류를 막으려면 C:\\TB710FU_OneUI9 같은 짧은 영문 경로로 옮겨 주세요.";
                _lblPathWarn.Visible = true;
            }
            else
            {
                _lblPathWarn.Visible = false;
            }
        }

        private T ReadUi<T>(Func<T> getter)
        {
            if (InvokeRequired) return (T)Invoke(getter);
            return getter();
        }

        private DialogResult ShowMsg(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            Func<DialogResult> showTop = () =>
            {
                bool prevTop = this.TopMost;
                try
                {
                    if (this.WindowState == FormWindowState.Minimized)
                        this.WindowState = FormWindowState.Normal;
                    this.TopMost = true;
                    this.BringToFront();
                    this.Activate();
                    return MessageBox.Show(this, text, caption, buttons, icon);
                }
                finally
                {
                    this.TopMost = prevTop;
                }
            };
            if (InvokeRequired) return (DialogResult)Invoke(showTop);
            return showTop();
        }

        private void AppendLog(string msg)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => AppendLog(msg))); return; }
            string line = string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, msg);
            _txtLog.AppendText(line + "\r\n");
        }

        private void SetStatus(string msg, int progressPercent = -1)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => SetStatus(msg, progressPercent))); return; }
            _lblStatus.Text = msg;
            if (progressPercent >= 0 && progressPercent <= 100)
            {
                _progress.Style = ProgressBarStyle.Continuous;
                _progress.Value = progressPercent;
            }
        }

        private void SetBusy(bool busy)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => SetBusy(busy))); return; }
            _busy = busy;
            _btnRefresh.Enabled = !busy;
            _btnPickRom.Enabled = !busy;
            _btnDiagAdb.Enabled = !busy;
            _btnCheckEdlOnly.Enabled = !busy;
            _btnInstallDriver.Enabled = !busy;
            _btnRebootEdl.Enabled = !busy;
            _btnStartBackup.Enabled = !busy;
            _btnStartRestore.Enabled = !busy;
            _btnVerifyFiles.Enabled = !busy;
            _btnStartFlash.Enabled = !busy;
            _btnInstallKsuApk.Enabled = !busy;
            _btnPushRootMods.Enabled = !busy;
            _btnRebootNormal.Enabled = !busy;
            _btnCancel.Enabled = busy;
        }

        private async Task RunGuardedAsync(string taskName, Func<CancellationToken, Task> work)
        {
            if (_busy) return;
            _cts = new CancellationTokenSource();
            SetBusy(true);
            SetStatus(taskName + " 진행 중...", 0);
            AppendLog("============================================================");
            AppendLog("시작: " + taskName);
            try
            {
                await Task.Run(() => work(_cts.Token), _cts.Token);
                SetStatus(taskName + " 완료!", 100);
                AppendLog("완료: " + taskName);
            }
            catch (OperationCanceledException)
            {
                SetStatus(taskName + " 중단됨", 0);
                AppendLog("[중단] 사용자가 작업을 중단했습니다.");
            }
            catch (Exception ex)
            {
                SetStatus("오류: " + ex.Message, 0);
                AppendLog("[오류] " + ex.Message);
                ShowMsg(ex.Message, taskName + " 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                _cts.Dispose();
                _cts = null;
            }
            await RefreshConnectionStatusAsync();
        }

        private void SaveLogToFile()
        {
            using (var dlg = new SaveFileDialog { Filter = "텍스트 파일 (*.txt)|*.txt", FileName = "TB710FU_Tool_Log_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt" })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    File.WriteAllText(dlg.FileName, _txtLog.Text, Encoding.UTF8);
                    MessageBox.Show("로그를 저장했습니다:\n" + dlg.FileName, "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        // =====================================================================
        // External tool runners (ADB & EDL)
        // =====================================================================
        private string GetAdbExe()
        {
            string bundled = Path.Combine(_romDir, "tools", "adb", "adb.exe");
            if (File.Exists(bundled)) return bundled;
            string local = Path.Combine(_baseDir, "tools", "adb", "adb.exe");
            if (File.Exists(local)) return local;
            return "adb.exe";
        }

        private Tuple<int, string> RunProcess(string exe, string args, string workDir, CancellationToken ct, Action<string> onLine = null, int timeoutMs = 0)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = string.IsNullOrEmpty(workDir) ? _romDir : workDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            // Keep ADB temp/home inside tool work folder to avoid Korean username path issues
            string adbTmp = Path.Combine(_romDir, "work", "adb_tmp");
            try { Directory.CreateDirectory(adbTmp); } catch { adbTmp = Path.GetTempPath(); }
            psi.EnvironmentVariables["TEMP"] = adbTmp;
            psi.EnvironmentVariables["TMP"] = adbTmp;
            psi.EnvironmentVariables["ANDROID_USER_HOME"] = adbTmp;
            psi.EnvironmentVariables["HOME"] = adbTmp;

            var sb = new StringBuilder();
            using (var proc = new Process { StartInfo = psi })
            {
                proc.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (sb) sb.AppendLine(e.Data);
                        if (onLine != null) onLine(e.Data);
                    }
                };
                proc.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (sb) sb.AppendLine(e.Data);
                        if (onLine != null) onLine(e.Data);
                    }
                };
                var sw = Stopwatch.StartNew();
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                while (!proc.WaitForExit(150))
                {
                    if (ct.IsCancellationRequested)
                    {
                        try { proc.Kill(); } catch { }
                        ct.ThrowIfCancellationRequested();
                    }
                    if (timeoutMs > 0 && sw.ElapsedMilliseconds > timeoutMs)
                    {
                        try { proc.Kill(); } catch { }
                        throw new Exception(string.Format(
                            "장치 응답 시간 초과({0}초, {1}).\n" +
                            "USB 케이블을 다른 포트(본체 뒷면 USB 3.0 권장)에 다시 꽂고, 태블릿 전원을 완전히 끈 뒤 9008 모드로 다시 진입해 시도해 주세요.",
                            timeoutMs / 1000, Path.GetFileName(exe)));
                    }
                }
                proc.WaitForExit();
                return Tuple.Create(proc.ExitCode, sb.ToString());
            }
        }

        private string FindEdlComPort(out bool raw9008Present)
        {
            raw9008Present = false;
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DeviceID FROM Win32_PnPEntity WHERE DeviceID LIKE '%VID_05C6&PID_9008%'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        raw9008Present = true;
                        string name = (obj["Name"] ?? "").ToString();
                        var m = Regex.Match(name, @"\((COM\d+)\)");
                        if (m.Success) return m.Groups[1].Value;
                    }
                }
            }
            catch { }
            return null;
        }

        private string GetFirstAdbDevice(CancellationToken ct)
        {
            try
            {
                var r = RunProcess(GetAdbExe(), "devices", _romDir, ct);
                foreach (var line in r.Item2.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (line.StartsWith("List of devices") || line.StartsWith("*")) continue;
                    var parts = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && parts[1] == "device") return parts[0];
                }
            }
            catch { }
            return null;
        }

        private async Task RefreshConnectionStatusAsync()
        {
            string adbDev = null;
            string edlPort = null;
            bool raw9008 = false;

            await Task.Run(() =>
            {
                edlPort = FindEdlComPort(out raw9008);
                adbDev = GetFirstAdbDevice(CancellationToken.None);
            });

            if (adbDev != null)
            {
                _lblAdbStatus.Text = "ADB: 연결됨 (" + adbDev + ")";
                _lblAdbStatus.ForeColor = SuccessGreen;
            }
            else
            {
                _lblAdbStatus.Text = "ADB: 미연결";
                _lblAdbStatus.ForeColor = TextSub;
            }

            if (edlPort != null)
            {
                _lblEdlStatus.Text = "9008(EDL): 연결됨 (" + edlPort + ")";
                _lblEdlStatus.ForeColor = SuccessGreen;
            }
            else if (raw9008)
            {
                _lblEdlStatus.Text = "9008(EDL): 드라이버 필요!";
                _lblEdlStatus.ForeColor = WarnAmber;
            }
            else
            {
                _lblEdlStatus.Text = "9008(EDL): 미연결";
                _lblEdlStatus.ForeColor = TextSub;
            }
        }

        // =====================================================================
        // Tab 1: Diagnostics, Driver, EDL Reboot
        // =====================================================================
        private string AdbShell(string cmd, CancellationToken ct)
        {
            return RunProcess(GetAdbExe(), "shell \"" + cmd + "\"", _romDir, ct).Item2.Trim();
        }

        private async Task RunAdbDiagnosticsAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("ADB로 연결된 태블릿이 없습니다.\nUSB 케이블을 연결하고 태블릿에서 'USB 디버깅'을 허용해 주세요.");

            AppendLog("ADB 기기 감지: " + dev);
            SetStatus("기기 정보 수집 중...", 35);

            string model = AdbShell("getprop ro.product.model", ct);
            string device = AdbShell("getprop ro.product.device", ct);
            string prodName = AdbShell("getprop ro.product.name", ct);
            string vndDevice = AdbShell("getprop ro.product.vendor.device", ct);
            string vndModel = AdbShell("getprop ro.product.vendor.model", ct);
            string androidVer = AdbShell("getprop ro.build.version.release", ct);
            string secPatch = AdbShell("getprop ro.build.version.security_patch", ct);
            string slot = AdbShell("getprop ro.boot.slot_suffix", ct);
            string locked = AdbShell("getprop ro.boot.flash.locked", ct);
            string vboot = AdbShell("getprop ro.boot.verifiedbootstate", ct);
            string oneui = AdbShell("getprop ro.build.version.oneui", ct);
            string regionCode = AdbShell("getprop ro.boot.countrycode", ct);
            string battRaw = AdbShell("dumpsys battery | grep level", ct);
            string batt = Regex.Match(battRaw, @"level:\s*(\d+)").Groups[1].Value;

            bool isTb710 = (vndDevice + " " + vndModel + " " + model + " " + device).ToUpperInvariant().Contains("TB710")
                           || (device == "gts9wifi" && vndDevice.ToUpperInvariant().Contains("TB710"));
            bool isOneUi = !string.IsNullOrEmpty(oneui);
            bool isSlotA = string.IsNullOrEmpty(slot) || slot == "_a";

            var sb = new StringBuilder();
            sb.AppendLine("━━━ 태블릿 자동 진단 결과 ━━━");
            sb.AppendLine(string.Format("• 연결 기기 시리얼   : {0}", dev));
            sb.AppendLine(string.Format("• 하드웨어(Vendor)   : {0} / {1}  {2}", vndModel, vndDevice, isTb710 ? "[TB710FU 정상 일치]" : "[주의: 모델 재확인 필요]"));
            sb.AppendLine(string.Format("• 현재 시스템        : {0} (Android {1}, 보안패치 {2})", isOneUi ? "삼성 One UI (버전코드 " + oneui + ")" : model + " / " + prodName, androidVer, secPatch));
            sb.AppendLine(string.Format("• 활성 슬롯          : {0}  {1}", string.IsNullOrEmpty(slot) ? "(단일)" : slot, isSlotA ? "[A 슬롯 정상]" : "[⚠ B 슬롯! 설치 전 A 슬롯 복구 필요]"));
            sb.AppendLine(string.Format("• 부트로더 / 보안    : locked={0}, verifiedboot={1}", locked, vboot));
            sb.AppendLine(string.Format("• 배터리 잔량        : {0}%  {1}", string.IsNullOrEmpty(batt) ? "확인불가" : batt, (!string.IsNullOrEmpty(batt) && int.Parse(batt) < 50) ? "[⚠ 50% 이상 충전 후 설치 권장!]" : "[안전]"));
            if (!string.IsNullOrEmpty(regionCode))
                sb.AppendLine(string.Format("• 기기 지역 코드     : {0}", regionCode));
            sb.AppendLine();
            sb.AppendLine("━━━ 권장 설치 설정 ━━━");
            if (isOneUi)
                sb.AppendLine("• 이미 One UI 9 환경입니다 → [③ 원클릭 롬 설치]에서 '데이터 유지 (NO-WIPE)' 업그레이드 또는 '자동 초기화 (WIPE)' 모두 가능합니다.");
            else
                sb.AppendLine("• 순정 ZUI / 타 롬 환경입니다 → [③ 원클릭 롬 설치]에서 반드시 '최초 설치 — 자동 초기화 (WIPE)'를 선택해 주세요!");

            string summary = sb.ToString();
            Invoke((Action)(() =>
            {
                _txtDiagSummary.Text = summary;
                if (isOneUi) _rbNoWipe.Checked = true;
                else _rbWipe.Checked = true;
            }));
            AppendLog(summary);
            await Task.FromResult(0);
        }

        private async Task InstallEdlDriverAsync(CancellationToken ct)
        {
            string inf = Path.Combine(_romDir, "tools", "driver", "Lenovo_ser.inf");
            if (!File.Exists(inf))
                throw new Exception("9008 드라이버 파일이 없습니다:\n" + inf);

            AppendLog("Qualcomm 9008 USB 드라이버 설치 요청 (관리자 권한 창에서 '예'를 눌러주세요)...");
            SetStatus("관리자 권한 승인 대기 중...", 40);
            var psi = new ProcessStartInfo
            {
                FileName = "pnputil.exe",
                Arguments = "/add-driver \"" + inf + "\" /install",
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using (var p = Process.Start(psi))
            {
                p.WaitForExit();
                if (p.ExitCode != 0 && p.ExitCode != 3010)
                    throw new Exception("드라이버 설치 실패 (pnputil 종료코드: " + p.ExitCode + ")");
            }
            AppendLog("9008 드라이버 설치 완료!");
            ShowMsg("Qualcomm 9008 드라이버 설치가 완료되었습니다.", "드라이버 설치 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task RebootToEdlAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("ADB 연결된 태블릿이 없습니다. USB 디버깅을 켜거나 수동 버튼으로 9008 모드에 진입해 주세요.");
            AppendLog("adb reboot edl 명령 전송 중...");
            var r = RunProcess(GetAdbExe(), "reboot edl", _romDir, ct);
            if (r.Item1 != 0)
                throw new Exception("9008 모드 진입 명령 실패: " + r.Item2);
            AppendLog("태블릿이 9008(EDL) 모드로 재부팅됩니다 (화면이 꺼진 검은 화면 상태가 정상입니다). 3초 후 포트를 확인합니다...");
            await Task.Delay(3500, ct);
        }

        // =====================================================================
        // Tab 2: Backup & Restore
        // =====================================================================
        private async Task RunBackupAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("백업을 진행하려면 태블릿을 USB 디버깅(ADB) 상태로 연결해 주세요.");

            string rootDir = ReadUi(() => _txtBackupDir.Text.Trim());
            bool bkMedia = ReadUi(() => _chkBkMedia.Checked);
            bool bkDocs = ReadUi(() => _chkBkDocs.Checked);
            bool bkApks = ReadUi(() => _chkBkApks.Checked);
            bool bkSettings = ReadUi(() => _chkBkSettings.Checked);
            if (string.IsNullOrEmpty(rootDir)) rootDir = Path.Combine(_romDir, "BACKUPS");
            string dstDir = Path.Combine(rootDir, "TB710FU_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(dstDir);
            AppendLog("백업 저장 폴더: " + dstDir);

            var sdFolders = new List<string>();
            if (bkMedia) sdFolders.AddRange(new[] { "DCIM", "Pictures", "Movies", "Music" });
            if (bkDocs) sdFolders.AddRange(new[] { "Download", "Documents" });

            int totalSteps = sdFolders.Count + (bkApks ? 1 : 0) + (bkSettings ? 1 : 0);
            int curStep = 0;

            foreach (var folder in sdFolders)
            {
                ct.ThrowIfCancellationRequested();
                curStep++;
                SetStatus(string.Format("저장소 백업 중 ({0}/{1}): /sdcard/{2}", curStep, Math.Max(1, totalSteps), folder), curStep * 90 / Math.Max(1, totalSteps));
                var chk = RunProcess(GetAdbExe(), "shell \"[ -d /sdcard/" + folder + " ] && echo OK\"", _romDir, ct);
                if (!chk.Item2.Contains("OK"))
                {
                    AppendLog("  건너뜀 (폴더 없음): /sdcard/" + folder);
                    continue;
                }
                string outSub = Path.Combine(dstDir, "sdcard");
                Directory.CreateDirectory(outSub);
                AppendLog("  복사 중: /sdcard/" + folder + " -> " + outSub);
                var r = RunProcess(GetAdbExe(), string.Format("pull \"/sdcard/{0}\" \"{1}\"", folder, outSub), _romDir, ct);
                AppendLog("  완료: /sdcard/" + folder + " (rc=" + r.Item1 + ")");
            }

            if (bkApks)
            {
                curStep++;
                SetStatus("사용자 앱 APK 백업 중...", curStep * 90 / Math.Max(1, totalSteps));
                string apkDir = Path.Combine(dstDir, "apks");
                Directory.CreateDirectory(apkDir);
                var pkgs = RunProcess(GetAdbExe(), "shell \"pm list packages -3 -f\"", _romDir, ct).Item2;
                int okCnt = 0;
                foreach (var rawLine in pkgs.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    ct.ThrowIfCancellationRequested();
                    var m = Regex.Match(rawLine.Trim(), @"^package:(.+)=([^=]+)$");
                    if (!m.Success) continue;
                    string apkPath = m.Groups[1].Value.Trim();
                    string pkgName = m.Groups[2].Value.Trim();
                    if (!apkPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
                    string dstApk = Path.Combine(apkDir, pkgName + ".apk");
                    var pr = RunProcess(GetAdbExe(), string.Format("pull \"{0}\" \"{1}\"", apkPath, dstApk), _romDir, ct);
                    if (pr.Item1 == 0 && File.Exists(dstApk)) { okCnt++; AppendLog("  APK 백업: " + pkgName); }
                }
                AppendLog(string.Format("사용자 앱 APK 총 {0}개 백업 완료.", okCnt));
            }

            if (bkSettings)
            {
                curStep++;
                SetStatus("설정 요약 기록 저장 중...", 95);
                var info = new StringBuilder();
                info.AppendLine("TB710FU Backup Summary - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                info.AppendLine("=== Installed 3rd-party packages ===");
                info.AppendLine(RunProcess(GetAdbExe(), "shell \"pm list packages -3\"", _romDir, ct).Item2);
                info.AppendLine("=== System settings ===");
                info.AppendLine(RunProcess(GetAdbExe(), "shell \"settings list system\"", _romDir, ct).Item2);
                File.WriteAllText(Path.Combine(dstDir, "backup_info.txt"), info.ToString(), Encoding.UTF8);
            }

            AppendLog("백업 완료! 위치: " + dstDir);
            ShowMsg("백업이 완료되었습니다!\n\n저장 위치:\n" + dstDir, "백업 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task RunRestoreAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null)
                throw new Exception("복원을 진행하려면 태블릿을 USB 디버깅(ADB) 상태로 연결해 주세요.");

            string srcDir = ReadUi(() => _txtBackupDir.Text.Trim());
            if (!Directory.Exists(srcDir))
                throw new Exception("선택한 백업 폴더가 존재하지 않습니다:\n" + srcDir);

            string sdSrc = Path.Combine(srcDir, "sdcard");
            string apkSrc = Path.Combine(srcDir, "apks");
            if (!Directory.Exists(sdSrc) && !Directory.Exists(apkSrc))
                throw new Exception("선택한 폴더 안에 'sdcard' 또는 'apks' 백업 폴더가 없습니다.\n날짜별 백업 폴더(TB710FU_YYYYMMDD_HHMMSS)를 직접 선택해 주세요.");

            var ask = ShowMsg("아래 백업 폴더의 파일과 앱을 태블릿으로 복원할까요?\n\n" + srcDir, "복원 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ask != DialogResult.Yes) return;

            if (Directory.Exists(sdSrc))
            {
                var dirs = Directory.GetDirectories(sdSrc);
                for (int i = 0; i < dirs.Length; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string name = Path.GetFileName(dirs[i]);
                    SetStatus(string.Format("저장소 복원 중 ({0}/{1}): {2}", i + 1, dirs.Length, name), (i + 1) * 50 / Math.Max(1, dirs.Length));
                    AppendLog("  복원 중: " + name + " -> /sdcard/");
                    var r = RunProcess(GetAdbExe(), string.Format("push \"{0}\" \"/sdcard/\"", dirs[i]), _romDir, ct);
                    AppendLog("  완료: " + name + " (rc=" + r.Item1 + ")");
                }
            }

            if (Directory.Exists(apkSrc))
            {
                var apks = Directory.GetFiles(apkSrc, "*.apk");
                int okCnt = 0;
                for (int i = 0; i < apks.Length; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string fn = Path.GetFileName(apks[i]);
                    SetStatus(string.Format("앱 설치 중 ({0}/{1}): {2}", i + 1, apks.Length, fn), 50 + (i + 1) * 48 / Math.Max(1, apks.Length));
                    var r = RunProcess(GetAdbExe(), string.Format("install -r \"{0}\"", apks[i]), _romDir, ct);
                    if (r.Item1 == 0 && r.Item2.Contains("Success")) { okCnt++; AppendLog("  앱 복원 성공: " + fn); }
                    else AppendLog("  앱 복원 건너뜀(분할 APK 등): " + fn);
                }
                AppendLog(string.Format("APK 복원 완료: {0}/{1}개 성공", okCnt, apks.Length));
            }

            ShowMsg("백업 복원이 완료되었습니다!", "복원 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        // =====================================================================
        // Tab 3: SHA-256 Verify + Safe EDL 9008 Flasher (100% parity with install.ps1)
        // =====================================================================
        private Dictionary<string, string> LoadSha256Sums()
        {
            string sumFile = Path.Combine(_romDir, "SHA256SUMS.txt");
            if (!File.Exists(sumFile))
                throw new Exception("SHA256SUMS.txt 파일이 없습니다:\n" + sumFile);

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(sumFile))
            {
                var m = Regex.Match(line.Trim(), @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                if (m.Success) map[m.Groups[2].Value.Trim().Replace('\\', '/')] = m.Groups[1].Value.ToUpperInvariant();
            }
            return map;
        }

        private string ComputeSha256(string path, CancellationToken ct)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024))
            {
                byte[] buf = new byte[1024 * 1024];
                int read;
                while ((read = fs.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    sha.TransformBlock(buf, 0, read, null, 0);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToUpperInvariant();
            }
        }

        private List<ProgramItem> PrepareBootVariantAndPlan(string region, bool useKsu, Dictionary<string, string> sums, out string planXmlPath, CancellationToken ct)
        {
            string imagesDir = Path.Combine(_romDir, "images");
            string workDir = Path.Combine(_romDir, "work");
            Directory.CreateDirectory(workDir);

            // Stage selected boot variant (images_noroot vs images_ksu) cleanly into images/
            string bootVariantFolder = useKsu ? "images_ksu" : "images_noroot";
            string bootVariantDir = Path.Combine(_romDir, bootVariantFolder);
            if (Directory.Exists(bootVariantDir))
            {
                AppendLog(string.Format("부팅 모드 준비: {0} ({1})", useKsu ? "KernelSU Next v3.4.2 루팅 포함" : "순정 비루팅", bootVariantFolder));
                foreach (var bf in new[] { "init_boot_a.img", "vbmeta_a.img", "vbmeta_a-prc.img" })
                {
                    string src = Path.Combine(bootVariantDir, bf);
                    string dst = Path.Combine(imagesDir, bf);
                    if (!File.Exists(src))
                        throw new Exception("부팅 변형 파일이 없습니다: " + src);
                    File.Copy(src, dst, true);
                    // Override expected hash for this filename from bootVariantFolder entry in SHA256SUMS.txt
                    string key = bootVariantFolder + "/" + bf;
                    if (sums.ContainsKey(key))
                        sums[bf] = sums[key];
                }
            }
            else if (useKsu)
            {
                throw new Exception("images_ksu 폴더가 없습니다. 배포 패키지가 완전한지 확인해 주세요.");
            }

            string origXml = Path.Combine(_romDir, "rawprogram-tb710-oneui9.xml");
            if (!File.Exists(origXml))
                throw new Exception("rawprogram-tb710-oneui9.xml 파일이 없습니다.");

            var doc = new XmlDocument();
            doc.Load(origXml);
            var nodes = doc.SelectNodes("//program");
            var items = new List<ProgramItem>();
            int swapped = 0;

            foreach (XmlNode node in nodes)
            {
                var fnAttr = node.Attributes["filename"];
                string fn = fnAttr.Value;
                if (region == "PRC")
                {
                    if (fn == "vendor_boot_a.img") { fn = "vendor_boot_a-prc.img"; fnAttr.Value = fn; swapped++; }
                    else if (fn == "vbmeta_a.img") { fn = "vbmeta_a-prc.img"; fnAttr.Value = fn; swapped++; }
                    else if (fn == "dtbo_a.img") { fn = "dtbo_a-prc.img"; fnAttr.Value = fn; swapped++; }
                }
                items.Add(new ProgramItem
                {
                    Filename = fn,
                    NumSectors = long.Parse(node.Attributes["num_partition_sectors"].Value),
                    Lun = int.Parse(node.Attributes["physical_partition_number"].Value),
                    StartSector = long.Parse(node.Attributes["start_sector"].Value)
                });
            }

            if (region == "PRC" && swapped != 3)
                throw new Exception("rawprogram XML에서 PRC 부팅 파일 치환에 실패했습니다.");

            planXmlPath = Path.Combine(workDir, string.Format("rawprogram-{0}-{1}.xml", region.ToLowerInvariant(), useKsu ? "ksu" : "noroot"));
            File.WriteAllText(planXmlPath, doc.OuterXml.Replace("><", ">\n<") + "\n", new UTF8Encoding(false));
            return items;
        }

        private void VerifyEdlToolsOnly(Dictionary<string, string> sums, CancellationToken ct)
        {
            string edlDir = Path.Combine(_romDir, "tools", "edl");
            foreach (var tool in new[] { "fh_loader.exe", "QSaharaServer.exe", "xbl_s_devprg_ns.melf" })
            {
                string p = Path.Combine(edlDir, tool);
                if (!File.Exists(p)) throw new Exception("EDL 도구가 없습니다: " + p);
                string h = ComputeSha256(p, ct);
                if (!sums.ContainsKey("tools/edl/" + tool) || h != sums["tools/edl/" + tool])
                    throw new Exception("EDL 도구 손상(SHA-256 불일치): tools\\edl\\" + tool);
            }
            AppendLog("  OK  EDL 도구 3종 무결성 통과");
        }

        private void VerifyAllFiles(List<ProgramItem> items, Dictionary<string, string> sums, CancellationToken ct, int basePct, int spanPct)
        {
            string imagesDir = Path.Combine(_romDir, "images");
            VerifyEdlToolsOnly(sums, ct);

            for (int i = 0; i < items.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var it = items[i];
                string f = Path.Combine(imagesDir, it.Filename);
                if (!File.Exists(f)) throw new Exception("이미지 파일 없음: " + it.Filename);
                long len = new FileInfo(f).Length;
                if (len != it.NumSectors * 4096L)
                    throw new Exception(string.Format("파일 크기 불일치: {0} (실제 {1}, 예상 {2})", it.Filename, len, it.NumSectors * 4096L));
                SetStatus(string.Format("이미지 무결성 확인 중 ({0}/{1}): {2}", i + 1, items.Count, it.Filename), basePct + (i + 1) * spanPct / items.Count);
                string h = ComputeSha256(f, ct);
                if (!sums.ContainsKey(it.Filename) || h != sums[it.Filename])
                    throw new Exception("파일 손상(SHA-256 불일치): " + it.Filename);
                AppendLog("  OK  " + it.Filename);
            }
        }

        private async Task RunVerifyFilesOnlyAsync(CancellationToken ct)
        {
            string region = ReadUi(() => _rbPrc.Checked ? "PRC" : "ROW");
            bool useKsu = ReadUi(() => _rbKsu.Checked);
            var sums = LoadSha256Sums();
            string planXml;
            var items = PrepareBootVariantAndPlan(region, useKsu, sums, out planXml, ct);
            VerifyAllFiles(items, sums, ct, 0, 98);
            ShowMsg(string.Format("모든 이미지 파일과 EDL 도구의 무결성(SHA-256)이 100% 정상입니다!\n(선택 옵션: {0} / {1})", region, useKsu ? "KernelSU 루팅" : "순정 비루팅"),
                "무결성 검사 통과", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private Dictionary<string, GptEntry> ParseGpt(string file)
        {
            byte[] b = File.ReadAllBytes(file);
            if (b.Length < 4096 + 92 || Encoding.ASCII.GetString(b, 4096, 8) != "EFI PART")
                throw new Exception("파티션 표(GPT)를 읽지 못했습니다: " + file);
            long entLba = BitConverter.ToInt64(b, 4096 + 72);
            uint n = BitConverter.ToUInt32(b, 4096 + 80);
            uint sz = BitConverter.ToUInt32(b, 4096 + 84);
            var map = new Dictionary<string, GptEntry>();
            for (int i = 0; i < n; i++)
            {
                int o = (int)(entLba * 4096 + i * sz);
                if (o + 128 > b.Length) break;
                long first = BitConverter.ToInt64(b, o + 32);
                if (first == 0) continue;
                string name = Encoding.Unicode.GetString(b, o + 56, 72).TrimEnd('\0');
                map[name] = new GptEntry
                {
                    First = first,
                    Last = BitConverter.ToInt64(b, o + 40),
                    Attr = BitConverter.ToUInt64(b, o + 48)
                };
            }
            return map;
        }

        private ulong ReadAvbRollbackIndex(string file)
        {
            byte[] b = File.ReadAllBytes(file);
            if (b.Length < 128 || Encoding.ASCII.GetString(b, 0, 4) != "AVB0") return 0;
            byte[] slice = new byte[8];
            Array.Copy(b, 112, slice, 0, 8);
            Array.Reverse(slice);
            return BitConverter.ToUInt64(slice, 0);
        }

        private async Task RunEdlFlashAsync(bool checkOnly, CancellationToken ct)
        {
            string region = ReadUi(() => _rbPrc.Checked ? "PRC" : "ROW");
            bool noWipe = ReadUi(() => _rbNoWipe.Checked);
            bool useKsu = ReadUi(() => _rbKsu.Checked);

            if (!checkOnly)
            {
                string warn = string.Format(
                    "아래 설정으로 TB710FU One UI 9.0 롬을 설치합니다.\n\n" +
                    "• 하드웨어 지역 : {0}\n" +
                    "• 설치 방식     : {1}\n" +
                    "• 루팅 여부     : {2}\n\n" +
                    "{3}계속 진행할까요? (진행 중 절대 케이블을 뽑지 마세요!)",
                    region == "PRC" ? "중국 내수판 (PRC)" : "글로벌 정발판 (ROW)",
                    noWipe ? "데이터 유지 업그레이드 (NO-WIPE)" : "최초 설치 — 자동 초기화 (WIPE, 모든 데이터 삭제!)",
                    useKsu ? "KernelSU Next v3.4.2 루팅 포함" : "순정 (비루팅)",
                    noWipe ? "" : "⚠ 주의: 초기화 모드에서는 태블릿의 모든 데이터가 삭제됩니다!\n\n");
                if (ShowMsg(warn, "롬 설치 최종 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
            }

            string imagesDir = Path.Combine(_romDir, "images");
            string workDir = Path.Combine(_romDir, "work");
            string edlDir = Path.Combine(_romDir, "tools", "edl");
            string fh = Path.Combine(edlDir, "fh_loader.exe");
            string sahara = Path.Combine(edlDir, "QSaharaServer.exe");
            string loader = Path.Combine(edlDir, "xbl_s_devprg_ns.melf");

            var sums = LoadSha256Sums();
            string planXml;
            var items = PrepareBootVariantAndPlan(region, useKsu, sums, out planXml, ct);

            // 1. SHA-256 verification (v2.0: skip 15-image hash in checkOnly mode to prevent 9008 Sahara timeout!)
            if (checkOnly)
            {
                AppendLog("1단계: 사전 안전 검사 모드 — EDL 도구 3종만 빠르게 확인합니다 (9008 대기 시간 초과 방지).");
                SetStatus("1단계: EDL 도구 확인 중...", 15);
                VerifyEdlToolsOnly(sums, ct);
            }
            else
            {
                bool preRaw9008;
                string prePort = FindEdlComPort(out preRaw9008);
                if (prePort != null || preRaw9008)
                {
                    string timingWarn =
                        "현재 태블릿이 이미 9008(EDL) 모드로 연결되어 있습니다.\n\n" +
                        "1단계(롬 파일 무결성 검사)는 약 1~2분이 걸리므로, 미리 9008 상태로 연결해 두면 " +
                        "검사 도중 태블릿의 9008 대기 시간이 만료되어 3단계(Sahara) 오류가 발생할 수 있습니다.\n\n" +
                        "[가장 안정적인 순서]\n" +
                        "1) 지금 '예'를 눌러 1단계 파일 검사를 먼저 시작하세요.\n" +
                        "2) '2단계: 9008 기기 연결 확인 중' 문구가 뜰 때 케이블을 잠깐 뺐다가 9008 모드로 다시 연결하세요.\n\n" +
                        "이대로 계속 진행할까요?";
                    if (ShowMsg(timingWarn, "9008 연결 순서 안내 (v2.2.1)", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)
                        return;
                }
                else
                {
                    AppendLog("안내: 1단계 파일 검사(1~2분)가 끝난 뒤 '2단계' 문구가 나올 때 9008 모드로 연결해 주세요.");
                }
                AppendLog("1단계: 이미지 및 EDL 도구 무결성 검사 (1~2분 소요)...");
                VerifyAllFiles(items, sums, ct, 0, 25);
            }

            // 2. Wait for 9008 EDL COM port
            AppendLog("2단계: 9008(EDL) 기기 연결 확인 중...");
            SetStatus("태블릿을 9008(EDL) 모드로 연결하세요. 기다리는 중...", checkOnly ? 60 : 28);
            string port = null;
            bool driverPrompted = false;
            for (int k = 0; k < 150 && port == null; k++)
            {
                ct.ThrowIfCancellationRequested();
                bool raw9008;
                port = FindEdlComPort(out raw9008);
                if (port != null) break;
                if (raw9008 && !driverPrompted)
                {
                    driverPrompted = true;
                    AppendLog("9008 장치는 감지되었으나 COM 포트 드라이버가 없습니다. 드라이버를 자동 설치합니다...");
                    await InstallEdlDriverAsync(ct);
                    continue;
                }
                await Task.Delay(2000, ct);
            }
            if (port == null)
                throw new Exception("9008(EDL) 장치가 COM 포트로 인식되지 않았습니다.\n케이블 연결과 9008 드라이버를 확인한 뒤 다시 시도해 주세요.");

            string comArg = "\\\\.\\" + port;
            AppendLog("9008 포트 연결됨: " + port);

            // 3. Sahara firehose loader
            SetStatus("3단계: Firehose 로더 전송 중...", checkOnly ? 70 : 32);
            AppendLog("3단계: Firehose 로더 전송 시도 중...");
            bool saharaOk = false;
            try
            {
                var sr = RunProcess(sahara, string.Format("-p {0} -s \"13:{1}\"", comArg, loader), imagesDir, ct, null, 60000);
                saharaOk = sr.Item2.Contains("Sahara protocol completed");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppendLog("  Sahara 전송 응답 없음 (" + ex.Message.Replace("\r", " ").Replace("\n", " ") + ") — 이미 로더가 실행 중인지 확인(ping) 중...");
            }
            if (!saharaOk)
            {
                AppendLog("  Sahara 초기 응답 없음 — 이미 로더가 실행 중인지 확인(ping) 중...");
                string pingXml = WriteEdlXml(workDir, "ping.xml", "  <getsha256digest SECTOR_SIZE_IN_BYTES=\"4096\" num_partition_sectors=\"1\" physical_partition_number=\"0\" start_sector=\"9096\" />");
                try { SendEdlXml(fh, comArg, imagesDir, workDir, pingXml, ct, false, null, 30000); AppendLog("로더가 이미 실행 중입니다. 계속 진행합니다."); }
                catch (OperationCanceledException) { throw; }
                catch
                {
                    throw new Exception(
                        "Sahara(로더 전송) 응답 시간 초과 / 실패.\n\n" +
                        "[가장 흔한 원인]\n" +
                        "• 1단계 파일 검사(1~2분) 전부터 태블릿을 9008 모드로 미리 연결해 두어 대기 시간이 만료된 경우\n" +
                        "• 이전에 9008 연결을 시도했다가 완전히 끄지 않고 다시 연결한 경우\n" +
                        "• 레노버 RSA(Software Fix), LTBox, QFIL 또는 백신 프로그램이 9008 포트를 점유/차단한 경우\n\n" +
                        "[해결 방법]\n" +
                        "1) RSA / LTBox / QFIL 등 다른 플래싱 프로그램을 완전히 종료하세요.\n" +
                        "2) USB 케이블을 분리하고 태블릿 전원 버튼을 15초 이상 꾹 눌러 완전히 끄세요.\n" +
                        "3) 도구에서 [설치 시작]을 먼저 누른 뒤, '2단계: 9008 기기 연결 확인 중' 문구가 뜰 때 볼륨(+) 버튼만 꾹 누른 채 USB 케이블을 연결해 주세요.\n" +
                        "4) 계속 반복되면 PC 뒤쪽 메인보드 직결 USB 2.0 포트에 USB-A to C 케이블로 연결해 시도해 보세요.");
                }
            }
            else
            {
                AppendLog("Sahara 로더 전송 완료.");
            }

            // 4. GPT, Slot A, 4-partition Rollback Indices, pvmfw_a safety check + Auto-match vbmeta_system/boot/recovery (v1.3)
            SetStatus("4단계 (1/5): 파티션 표(GPT) 및 vbmeta 읽기 중...", checkOnly ? 75 : 35);
            AppendLog("4단계 (1/5): 기기 GPT 파티션 표 및 vbmeta 헤더 읽는 중...");
            string gpt0Path = Path.Combine(imagesDir, "gpt-lun0.bin");
            string gpt4Path = Path.Combine(imagesDir, "gpt-lun4.bin");
            string devVbSysPath = Path.Combine(imagesDir, "dev-vbmeta-sys.bin");
            string devVbMainPath = Path.Combine(imagesDir, "dev-vbmeta-main.bin");
            string devBootTailPath = Path.Combine(imagesDir, "dev-boot-tail.bin");
            string devRecTailPath = Path.Combine(imagesDir, "dev-rec-tail.bin");
            string devBootVbPath = Path.Combine(imagesDir, "dev-boot-vb.bin");
            string devRecVbPath = Path.Combine(imagesDir, "dev-rec-vb.bin");
            string devPvmfwPath = Path.Combine(imagesDir, "dev-pvmfw.bin");
            string customVbSysPath = Path.Combine(imagesDir, "vbmeta_system_a_custom.img");
            string customBootPath = Path.Combine(imagesDir, "boot_a_custom.img");
            string customRecPath = Path.Combine(imagesDir, "recovery_a_custom.img");

            var tempReadFiles = new[] { gpt0Path, gpt4Path, devVbSysPath, devVbMainPath, devBootTailPath, devRecTailPath, devBootVbPath, devRecVbPath, devPvmfwPath, customVbSysPath, customBootPath, customRecPath };
            foreach (var p in tempReadFiles)
                if (File.Exists(p)) File.Delete(p);

            string readChk = WriteEdlXml(workDir, "read-check.xml",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"gpt-lun0.bin\" num_partition_sectors=\"8\" physical_partition_number=\"0\" start_sector=\"0\" />",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"gpt-lun4.bin\" num_partition_sectors=\"8\" physical_partition_number=\"4\" start_sector=\"0\" />",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-vbmeta-sys.bin\" num_partition_sectors=\"16\" physical_partition_number=\"0\" start_sector=\"4990344\" />",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-vbmeta-main.bin\" num_partition_sectors=\"16\" physical_partition_number=\"4\" start_sector=\"136634\" />",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-boot-tail.bin\" num_partition_sectors=\"1\" physical_partition_number=\"4\" start_sector=\"136581\" />",
                "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-rec-tail.bin\" num_partition_sectors=\"1\" physical_partition_number=\"4\" start_sector=\"339589\" />");
            SendEdlXml(fh, comArg, imagesDir, workDir, readChk, ct, true, null, 90000);
            AppendLog("  OK  GPT 및 vbmeta 헤더 읽기 완료.");

            var g0 = ParseGpt(gpt0Path);
            var g4 = ParseGpt(gpt4Path);
            byte[] devVbSysBytes = File.ReadAllBytes(devVbSysPath);
            byte[] devVbMainBytes = File.ReadAllBytes(devVbMainPath);
            byte[] devBootTailBytes = File.ReadAllBytes(devBootTailPath);
            byte[] devRecTailBytes = File.ReadAllBytes(devRecTailPath);

            ulong devSysRI = AvbResigner.ReadRollbackIndex(devVbSysBytes, 0);
            ulong devMainRI = AvbResigner.ReadRollbackIndex(devVbMainBytes, 0);
            ulong romSysRI = ReadAvbRollbackIndex(Path.Combine(imagesDir, "vbmeta_system_a.img"));
            ulong romMainRI = ReadAvbRollbackIndex(Path.Combine(imagesDir, region == "PRC" ? "vbmeta_a-prc.img" : "vbmeta_a.img"));
            ulong romBootRI = 1736035200UL;
            ulong romRecRI = 1UL;

            // Also inspect device boot_a & recovery_a AVB rollback index if AVBf footer exists
            SetStatus("4단계 (2/5): boot_a · recovery_a 롤백 인덱스 확인 중...", checkOnly ? 79 : 37);
            AppendLog("4단계 (2/5): boot_a / recovery_a AVB 롤백 인덱스 확인 중...");
            ulong devBootRI = 0, devRecRI = 0;
            ulong bOrigSz, bVbOff, bVbSz, rOrigSz, rVbOff, rVbSz;
            var chainReads = new List<string>();
            bool hasBootFooter = AvbResigner.TryParseAvbFooter(devBootTailBytes, out bOrigSz, out bVbOff, out bVbSz) && bVbOff < 100663296UL;
            bool hasRecFooter = AvbResigner.TryParseAvbFooter(devRecTailBytes, out rOrigSz, out rVbOff, out rVbSz) && rVbOff < 104857600UL;
            if (hasBootFooter)
                chainReads.Add(string.Format("  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-boot-vb.bin\" num_partition_sectors=\"2\" physical_partition_number=\"4\" start_sector=\"{0}\" />", 112006L + (long)(bVbOff / 4096UL)));
            if (hasRecFooter)
                chainReads.Add(string.Format("  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-rec-vb.bin\" num_partition_sectors=\"2\" physical_partition_number=\"4\" start_sector=\"{0}\" />", 313990L + (long)(rVbOff / 4096UL)));
            if (chainReads.Count > 0)
            {
                SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "read-chain-ri.xml", chainReads.ToArray()), ct, true, null, 90000);
                if (hasBootFooter && File.Exists(devBootVbPath))
                    devBootRI = AvbResigner.ReadRollbackIndex(File.ReadAllBytes(devBootVbPath), (int)(bVbOff % 4096UL));
                if (hasRecFooter && File.Exists(devRecVbPath))
                    devRecRI = AvbResigner.ReadRollbackIndex(File.ReadAllBytes(devRecVbPath), (int)(rVbOff % 4096UL));
            }
            AppendLog("  OK  boot_a / recovery_a 롤백 읽기 완료.");

            foreach (var p in new[] { gpt0Path, gpt4Path, devVbSysPath, devVbMainPath, devBootTailPath, devRecTailPath, devBootVbPath, devRecVbPath })
                if (File.Exists(p)) File.Delete(p);

            SetStatus("4단계 (3/5): 기기 모델 · A슬롯 · 4종 롤백 검증 중...", checkOnly ? 83 : 39);

            var expected = new[]
            {
                Tuple.Create(0, "super", 9608L, 4990343L),
                Tuple.Create(0, "misc", 9096L, 9351L),
                Tuple.Create(0, "vbmeta_system_a", 4990344L, 4990359L),
                Tuple.Create(4, "boot_a", 112006L, 136581L),
                Tuple.Create(4, "vbmeta_a", 136634L, 136649L),
                Tuple.Create(4, "dtbo_a", 136650L, 142793L),
                Tuple.Create(4, "vendor_boot_a", 281670L, 306245L),
                Tuple.Create(4, "recovery_a", 313990L, 339589L),
                Tuple.Create(4, "init_boot_a", 340102L, 342149L)
            };
            foreach (var ex in expected)
            {
                var tbl = ex.Item1 == 0 ? g0 : g4;
                if (!tbl.ContainsKey(ex.Item2))
                    throw new Exception("필수 파티션이 없습니다: " + ex.Item2 + " (TB710FU 기기가 아닙니다!)");
                var r = tbl[ex.Item2];
                if (r.First != ex.Item3 || r.Last != ex.Item4)
                    throw new Exception(string.Format("파티션 {0} 위치 불일치({1}-{2}). 안전을 위해 설치를 중단합니다.", ex.Item2, r.First, r.Last));
            }

            ulong aAct = (g4["boot_a"].Attr >> 50) & 1UL;
            ulong bAct = g4.ContainsKey("boot_b") ? ((g4["boot_b"].Attr >> 50) & 1UL) : 0UL;
            AppendLog(string.Format("슬롯 상태: A active={0}, B active={1}", aAct, bAct));
            if (aAct != 1 || bAct == 1)
                throw new Exception("현재 B 슬롯이 활성 상태입니다!\nA 슬롯 상태에서만 설치해야 합니다. (타 롬 사용 중 B 슬롯인 경우 fastboot --set-active=a 또는 레노버 RSA 복구 후 시도해 주세요.)");

            string devMainKeySha1 = AvbResigner.ReadVbmetaPublicKeySha1(devVbMainBytes, 0);
            string keyShort = string.IsNullOrEmpty(devMainKeySha1) ? "확인불가" : devMainKeySha1.Substring(0, Math.Min(12, devMainKeySha1.Length)) + "...";
            AppendLog(string.Format("vbmeta_a 서명 키 검사: 기기={0} / 기준={1}...", keyShort, AvbResigner.ExpectedTestKeyRsa4096Sha1.Substring(0, 12)));
            if (devMainKeySha1 != AvbResigner.ExpectedTestKeyRsa4096Sha1)
            {
                try { SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "reset.xml", "  <power value=\"reset\" />"), ct, false, null, 30000); } catch { }
                if (devMainKeySha1 == AvbResigner.LenovoProdKeyRsa4096Sha1)
                {
                    throw new Exception(
                        "설치 차단: 레노버 공식 정식 키 전용 부트로더(abl_a)가 감지되었습니다!\n\n" +
                        "• 기기 vbmeta_a 서명 키 : " + devMainKeySha1 + " (레노버 정식 키)\n" +
                        "• 본 롬 필요 서명 키     : " + AvbResigner.ExpectedTestKeyRsa4096Sha1 + " (테스트키 호환)\n\n" +
                        "[원인]\n" +
                        "ZUXOS 1.5.04.445 / 1.5.04.470 이후 공식 순정 펌웨어(또는 공식 9008 복구)는 부팅 검증(abl_a)이 " +
                        "레노버 정식 키 전용으로 변경되어 있습니다.\n" +
                        "이 상태에서 부트로더가 잠긴 채 본 롬을 설치하면 첫 부팅 시 'Corrupt' 경고 및 Fastboot 반복 진입이 발생합니다.\n\n" +
                        "[조치]\n" +
                        "• 태블릿에 아무것도 쓰지 않고 안전하게 중단했으며, 태블릿을 자동 재부팅했습니다.\n" +
                        "• 1.5.04.428 이하 구버전, 글로벌 17.5.04.025, LTBox 경유 글로벌롬 등 테스트키 호환 abl_a 환경에서만 설치할 수 있습니다.");
                }
                throw new Exception(
                    "설치 차단: 기기의 vbmeta_a 서명 키가 테스트키 호환 버전과 일치하지 않습니다!\n\n" +
                    "• 기기 vbmeta_a 서명 키 : " + (devMainKeySha1 ?? "(없음/손상)") + "\n" +
                    "• 기준 서명 키           : " + AvbResigner.ExpectedTestKeyRsa4096Sha1 + "\n\n" +
                    "안전을 위해 태블릿에 아무것도 쓰지 않고 중단했으며, 태블릿을 자동 재부팅했습니다. (위 키 값을 커뮤니티에 제보해 주세요!)");
            }
            AppendLog("[OK] vbmeta_a 서명 키 호환 확인 (테스트키 호환 abl_a 환경 정상 일치).");

            AppendLog(string.Format("롤백 인덱스 검사: vbmeta_system(기기={0} / 기본={1}), vbmeta_a(기기={2} / 기본={3}), boot_a(기기={4} / 기본={5}), recovery_a(기기={6} / 기본={7})",
                devSysRI, romSysRI, devMainRI, romMainRI, devBootRI, romBootRI, devRecRI, romRecRI));

            if (devMainRI > romMainRI)
                throw new Exception(string.Format(
                    "기기의 메인 vbmeta_a 롤백 인덱스가 기준값보다 높습니다!\n" +
                    "• vbmeta_a       : 기기={0} (기준 {1})\n" +
                    "• vbmeta_system_a: 기기={2} (기준 {3})\n" +
                    "• boot_a         : 기기={4} (기준 {5})\n" +
                    "• recovery_a     : 기기={6} (기준 {7})\n\n" +
                    "안전을 위해 설치를 중단했습니다. (이 4개 숫자를 커뮤니티에 제보해 주세요!)",
                    devMainRI, romMainRI, devSysRI, romSysRI, devBootRI, romBootRI, devRecRI, romRecRI));

            bool planFlashesPvmfw = items.Any(it => it.Filename == "pvmfw_a.img");
            byte[] pfBytes = null;
            bool pvmfwMatches025 = true;
            if (planFlashesPvmfw)
            {
                AppendLog("[OK] v2.0 A17 pvmfw_a.img가 설치 계획에 포함되어 vbmeta_system_a와 100% 일치합니다.");
            }
            else if (g4.ContainsKey("pvmfw_a"))
            {
                SetStatus("4단계 (4/5): pvmfw_a 읽기 및 해시 대조 중...", checkOnly ? 88 : 40);
                AppendLog("4단계 (4/5): 기기 pvmfw_a(1MB) 읽는 중...");
                var pf = g4["pvmfw_a"];
                long pfSectors = pf.Last - pf.First + 1;
                string px = WriteEdlXml(workDir, "read-pvmfw.xml",
                    string.Format("  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"dev-pvmfw.bin\" num_partition_sectors=\"{0}\" physical_partition_number=\"4\" start_sector=\"{1}\" />", pfSectors, pf.First));
                SendEdlXml(fh, comArg, imagesDir, workDir, px, ct, true, null, 90000);
                pfBytes = File.ReadAllBytes(devPvmfwPath);
                string pfHex = BitConverter.ToString(pfBytes).Replace("-", "").ToLowerInvariant();
                pvmfwMatches025 = pfHex.Contains(ExpectedPvmfwHex);
                if (pvmfwMatches025)
                {
                    AppendLog("[OK] pvmfw_a 해시 일치 확인 (ZUI 025 기준과 동일).");
                    File.Delete(devPvmfwPath);
                }
                else
                {
                    File.Copy(devPvmfwPath, Path.Combine(workDir, "dev-pvmfw.bin"), true);
                    File.Delete(devPvmfwPath);
                    AppendLog("[안내] 기기의 pvmfw_a가 ZUI 025 기준과 다릅니다 (work\\dev-pvmfw.bin에 백업됨). 자동 맞춤 서명을 준비합니다...");
                }
            }

            bool needSysResign = (devSysRI > romSysRI) || (!pvmfwMatches025);
            bool needBootResign = (devBootRI > romBootRI);
            bool needRecResign = (devRecRI > romRecRI);
            bool needAnyResign = needSysResign || needBootResign || needRecResign;

            ulong targetSysRI = (devSysRI > romSysRI) ? devSysRI : romSysRI;
            ulong targetBootRI = (devBootRI > romBootRI) ? devBootRI : romBootRI;
            ulong targetRecRI = (devRecRI > romRecRI) ? devRecRI : romRecRI;

            byte[] customVbSysBytes = null;
            var resignSummaryList = new List<string>();

            if (needSysResign)
            {
                byte[] origVbSys = File.ReadAllBytes(Path.Combine(imagesDir, "vbmeta_system_a.img"));
                bool pvmfwUpdated;
                string sysDetail;
                customVbSysBytes = AvbResigner.ResignVbmetaSystem(origVbSys, targetSysRI, pfBytes, devVbSysBytes, out pvmfwUpdated, out sysDetail);
                resignSummaryList.Add("vbmeta_system_a(" + sysDetail + ")");
                AppendLog("[OK] v2.2.1 자동 맞춤 서명 검증 통과 (vbmeta_system_a): " + sysDetail);
            }
            if (needBootResign)
            {
                string bootDetail;
                AvbResigner.ResignFooterPartitionFileRsa4096(Path.Combine(imagesDir, "boot_a.img"), null, targetBootRI, "boot", true, out bootDetail);
                resignSummaryList.Add(bootDetail);
                AppendLog("[OK] v2.2.1 자동 맞춤 서명 검증 통과 (boot_a): " + bootDetail);
            }
            if (needRecResign)
            {
                string recDetail;
                AvbResigner.ResignFooterPartitionFileRsa4096(Path.Combine(imagesDir, "recovery_a.img"), null, targetRecRI, "recovery", true, out recDetail);
                resignSummaryList.Add(recDetail);
                AppendLog("[OK] v2.2.1 자동 맞춤 서명 검증 통과 (recovery_a): " + recDetail);
            }

            string resignSummary = string.Join(" / ", resignSummaryList.ToArray());
            AppendLog(string.Format("[PASS] 기기 안전 검증 완료 (TB710FU, A 슬롯, 지역={0}, 루팅={1}, 서명={2}).",
                region, useKsu ? "KSU" : "비루팅", needAnyResign ? "자동맞춤[" + resignSummary + "]" : "기본(v2.2.1)"));

            if (checkOnly)
            {
                SetStatus("사전 검사 완료 — 태블릿 자동 재부팅 중...", 96);
                try
                {
                    SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "reset.xml", "  <power value=\"reset\" />"), ct, false, null, 30000);
                    AppendLog("사전 검사 완료 — 9008 모드 해제를 위해 태블릿을 자동 재부팅했습니다.");
                }
                catch (Exception rex)
                {
                    AppendLog("안내: 사전 검사 후 자동 재부팅 명령 응답 생략 (" + rex.Message + ") — 화면이 꺼져 있으면 케이블 분리 후 전원 버튼을 15초 이상 눌러 재부팅하세요.");
                }

                string okMsg = needAnyResign
                    ? string.Format(
                        "기기 사전 안전 검사를 100% 통과했습니다! (기기에 아무것도 쓰지 않았습니다.)\n\n" +
                        "• vbmeta_a       : 기기={0} / 기본={1} [OK]\n" +
                        "• vbmeta_system_a: 기기={2} / 기본={3}\n" +
                        "• boot_a         : 기기={4} / 기본={5}\n" +
                        "• recovery_a     : 기기={6} / 기본={7}\n" +
                        "• pvmfw_a        : {8}\n\n" +
                        "도구 v2.2.1 자동 맞춤 서명 테스트 통과:\n→ {9}\n\n" +
                        "태블릿이 자동으로 재부팅됩니다.\n" +
                        "다음 설치 시 [③ 원클릭 롬 설치] 탭에서 [원클릭 롬 설치 시작]을 먼저 눌러 '2단계' 문구가 뜰 때, 전원을 완전히 끄고 볼륨(+) 버튼만 누른 채 연결해 주세요. (추가 롤백 증가 없음)",
                        devMainRI, romMainRI, devSysRI, romSysRI, devBootRI, romBootRI, devRecRI, romRecRI,
                        pvmfwMatches025 ? "v2.0 A17 기준 일치" : "기기 pvmfw 자동 맞춤 대상",
                        resignSummary)
                    : string.Format(
                        "기기 사전 안전 검사를 100% 통과했습니다! (기기에 아무것도 쓰지 않았습니다.)\n\n" +
                        "• vbmeta_a 키=테스트키 호환 [OK]\n• vbmeta_a={0}, vbmeta_system_a={1}, boot_a={2}, recovery_a={3}, pvmfw_a=일치\n\n" +
                        "태블릿이 자동으로 재부팅됩니다.\n" +
                        "다음 설치 시 [③ 원클릭 롬 설치] 탭에서 [원클릭 롬 설치 시작]을 먼저 눌러 '2단계' 문구가 뜰 때, 전원을 완전히 끄고 볼륨(+) 버튼만 누른 채 연결해 주세요.",
                        devMainRI, devSysRI, devBootRI, devRecRI);
                ShowMsg(okMsg, "사전 안전 검사 통과 (v2.2.1)", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
            if (needAnyResign)
            {
                SetStatus("4단계 (5/5): 자동 맞춤 서명 확인 대기 중...", 42);
                AppendLog("※ 자동 맞춤 서명 확인 창이 표시됩니다. 팝업에서 '예'를 눌러 계속 진행해 주세요...");
                string askMsg = string.Format(
                    "기기의 보안 버전(롤백 인덱스) 또는 pvmfw가 기본값(v2.2.1)과 다릅니다.\n\n" +
                    "• vbmeta_a       : 기기={0} (기준 {1})\n" +
                    "• vbmeta_system_a: 기기={2} (기준 {3})\n" +
                    "• boot_a         : 기기={4} (기준 {5})\n" +
                    "• recovery_a     : 기기={6} (기준 {7})\n" +
                    "• 자동 맞춤 내용 : {8}\n\n" +
                    "본인 기기 숫자에 딱 맞춘 서명 파일로 자동 교체하여 설치할까요?\n" +
                    "(기기의 롤백 인덱스를 추가로 올리지 않으며, 원본 롬 파일은 건드리지 않습니다.)",
                    devMainRI, romMainRI, devSysRI, romSysRI, devBootRI, romBootRI, devRecRI, romRecRI, resignSummary);
                if (ShowMsg(askMsg, "자동 맞춤 서명 확인 (v2.2.1)", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    AppendLog("[중단] 사용자가 자동 맞춤 서명 설치를 취소했습니다.");
                    return;
                }

                string planContent = File.ReadAllText(planXml, Encoding.UTF8);

                if (needSysResign)
                {
                    File.WriteAllBytes(customVbSysPath, customVbSysBytes);
                    string customSha = ComputeSha256(customVbSysPath, ct);
                    sums["vbmeta_system_a_custom.img"] = customSha;
                    if (!planContent.Contains("filename=\"vbmeta_system_a.img\""))
                        throw new Exception("설치 계획(XML)에서 vbmeta_system_a.img 항목을 찾지 못했습니다.");
                    planContent = planContent.Replace("filename=\"vbmeta_system_a.img\"", "filename=\"vbmeta_system_a_custom.img\"");
                    foreach (var it in items)
                        if (it.Filename == "vbmeta_system_a.img") it.Filename = "vbmeta_system_a_custom.img";
                    AppendLog("맞춤 서명 파일 생성 완료: vbmeta_system_a_custom.img (SHA256=" + customSha.Substring(0, 12) + "...)");
                }

                if (needBootResign)
                {
                    SetStatus("4단계: boot_a 기기 롤백 맞춤 서명 파일 생성 중...", 41);
                    string bootDetail;
                    AvbResigner.ResignFooterPartitionFileRsa4096(Path.Combine(imagesDir, "boot_a.img"), customBootPath, targetBootRI, "boot", false, out bootDetail);
                    string customBootSha = ComputeSha256(customBootPath, ct);
                    sums["boot_a_custom.img"] = customBootSha;
                    if (!planContent.Contains("filename=\"boot_a.img\""))
                        throw new Exception("설치 계획(XML)에서 boot_a.img 항목을 찾지 못했습니다.");
                    planContent = planContent.Replace("filename=\"boot_a.img\"", "filename=\"boot_a_custom.img\"");
                    foreach (var it in items)
                        if (it.Filename == "boot_a.img") it.Filename = "boot_a_custom.img";
                    AppendLog("맞춤 서명 파일 생성 완료: boot_a_custom.img (SHA256=" + customBootSha.Substring(0, 12) + "...)");
                }

                if (needRecResign)
                {
                    SetStatus("4단계: recovery_a 기기 롤백 맞춤 서명 파일 생성 중...", 43);
                    string recDetail;
                    AvbResigner.ResignFooterPartitionFileRsa4096(Path.Combine(imagesDir, "recovery_a.img"), customRecPath, targetRecRI, "recovery", false, out recDetail);
                    string customRecSha = ComputeSha256(customRecPath, ct);
                    sums["recovery_a_custom.img"] = customRecSha;
                    if (!planContent.Contains("filename=\"recovery_a.img\""))
                        throw new Exception("설치 계획(XML)에서 recovery_a.img 항목을 찾지 못했습니다.");
                    planContent = planContent.Replace("filename=\"recovery_a.img\"", "filename=\"recovery_a_custom.img\"");
                    foreach (var it in items)
                        if (it.Filename == "recovery_a.img") it.Filename = "recovery_a_custom.img";
                    AppendLog("맞춤 서명 파일 생성 완료: recovery_a_custom.img (SHA256=" + customRecSha.Substring(0, 12) + "...)");
                }

                planXml = Path.Combine(workDir, string.Format("rawprogram-{0}-{1}-custom.xml", region.ToLowerInvariant(), useKsu ? "ksu" : "noroot"));
                File.WriteAllText(planXml, planContent, new UTF8Encoding(false));
            }
            // 5. Flash 15 partitions
            AppendLog("5단계: 전체 파티션 기록 중 (약 8~10분 소요, 절대 케이블을 뽑지 마세요!)...");
            SetStatus("5단계: 태블릿에 롬 이미지 기록 중 (절대 케이블 분리 금지)...", 45);
            int flashedCount = 0;
            SendEdlXml(fh, comArg, imagesDir, workDir, planXml, ct, false, line =>
            {
                if (line.IndexOf("Finished sector", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    line.IndexOf("Opening", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flashedCount++;
                    int pct = Math.Min(82, 45 + flashedCount * 2);
                    SetStatus("5단계: 태블릿에 롬 이미지 기록 중...", pct);
                }
            });
            AppendLog("전체 파티션 기록 완료!");

            // 6. Verify SHA-256 of all 15 written partitions on UFS
            AppendLog("6단계: 기록된 전체 파티션 전체 SHA-256 재검사 중...");
            SetStatus("6단계: 기록된 내용 재검사 중...", 86);
            var vLines = items.Select(it =>
                string.Format("  <getsha256digest SECTOR_SIZE_IN_BYTES=\"4096\" num_partition_sectors=\"{0}\" physical_partition_number=\"{1}\" start_sector=\"{2}\" />",
                    it.NumSectors, it.Lun, it.StartSector)).ToArray();
            string vOut = SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "verify.xml", vLines), ct);
            var matches = Regex.Matches(vOut, @"Digest ([0-9A-Fa-f]{64})");
            if (matches.Count != items.Count)
                throw new Exception(string.Format("기록 재검사 응답 개수 불일치 (예상 {0}, 실제 {1})", items.Count, matches.Count));

            int bad = 0;
            for (int i = 0; i < items.Count; i++)
            {
                string got = matches[i].Groups[1].Value.ToUpperInvariant();
                bool ok = got == sums[items[i].Filename];
                if (!ok) bad++;
                AppendLog(string.Format("  {0}  {1}", ok ? "OK " : "BAD", items[i].Filename));
            }
            if (bad > 0)
                throw new Exception("기록 검증 실패 " + bad + "건! 케이블을 확인하고 다시 설치하거나 레노버 RSA로 복구하세요.");

            // 7. Auto wipe on first boot if WIPE selected
            if (!noWipe)
            {
                SetStatus("7단계: 첫 부팅 자동 초기화 예약 중...", 94);
                string misc0 = Path.Combine(imagesDir, "misc0.bin");
                string miscW = Path.Combine(imagesDir, "misc-wipe.bin");
                if (File.Exists(misc0)) File.Delete(misc0);
                SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "read-misc.xml", "  <read SECTOR_SIZE_IN_BYTES=\"4096\" file_sector_offset=\"0\" filename=\"misc0.bin\" num_partition_sectors=\"1\" physical_partition_number=\"0\" start_sector=\"9096\" />"), ct, true);
                byte[] m = File.ReadAllBytes(misc0);
                Array.Clear(m, 0, Math.Min(2048, m.Length));
                byte[] cmd = Encoding.ASCII.GetBytes("boot-recovery");
                Array.Copy(cmd, 0, m, 0, cmd.Length);
                byte[] rec = Encoding.ASCII.GetBytes("recovery\n--wipe_data\n--reason=TB710FU_OneUI9_Release_v2.2.1\n");
                Array.Copy(rec, 0, m, 64, rec.Length);
                File.WriteAllBytes(miscW, m);
                SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "write-misc.xml", "  <program SECTOR_SIZE_IN_BYTES=\"4096\" num_partition_sectors=\"1\" physical_partition_number=\"0\" start_sector=\"9096\" file_sector_offset=\"0\" filename=\"misc-wipe.bin\" sparse=\"false\" />"), ct);
                File.Delete(misc0);
                File.Delete(miscW);
                AppendLog("첫 부팅 자동 초기화 예약 완료.");
            }

            // 8. Reboot device
            SetStatus("8단계: 태블릿 자동 재부팅 중...", 98);
            SendEdlXml(fh, comArg, imagesDir, workDir, WriteEdlXml(workDir, "reset.xml", "  <power value=\"reset\" />"), ct);
            AppendLog("설치 완료! 태블릿이 자동으로 재부팅됩니다. (첫 부팅은 약 3~5분 걸릴 수 있습니다.)");
            ShowMsg(
                "TB710FU One UI 9.0 설치와 전체 파티션 무결성 재검사가 100% 완료되었습니다!\n\n" +
                "태블릿이 자동으로 재부팅됩니다.\n첫 부팅(초기화 포함)은 약 3~5분 정도 걸릴 수 있으니 잠시 기다려 주세요.",
                "설치 완료!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            finally
            {
                foreach (var cp in new[] { customVbSysPath, customBootPath, customRecPath })
                    if (File.Exists(cp))
                        try { File.Delete(cp); } catch { }
            }
        }

        private string WriteEdlXml(string workDir, string name, params string[] lines)
        {
            string p = Path.Combine(workDir, name);
            File.WriteAllText(p, "<?xml version=\"1.0\" ?>\n<data>\n" + string.Join("\n", lines) + "\n</data>\n", new UTF8Encoding(false));
            return p;
        }

        private string SendEdlXml(string fh, string comArg, string imagesDir, string workDir, string xmlPath, CancellationToken ct, bool readMode = false, Action<string> onLine = null, int timeoutMs = 0)
        {
            string args = string.Format("--port={0} --sendxml=\"{1}\" --search_path=\"{2}\" --memoryname=ufs --noprompt --zlpawarehost=1{3}",
                comArg, xmlPath, imagesDir, readMode ? " --convertprogram2read" : "");
            var r = RunProcess(fh, args, imagesDir, ct, onLine, timeoutMs);
            if (!r.Item2.Contains("All Finished Successfully"))
            {
                File.WriteAllText(Path.Combine(workDir, "last-error.txt"), r.Item2, Encoding.UTF8);
                throw new Exception("fh_loader 작업 실패 (" + Path.GetFileName(xmlPath) + "). work\\last-error.txt를 확인하세요.");
            }
            return r.Item2;
        }

        // =====================================================================
        // Tab 4: Optional Root Helpers
        // =====================================================================
        private async Task InstallKsuApkAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null) throw new Exception("ADB 연결된 태블릿이 없습니다.");
            string optDir = Path.Combine(_romDir, "optional_root");
            string apk = Directory.Exists(optDir) ? Directory.GetFiles(optDir, "KernelSU_Next*.apk").FirstOrDefault() : null;
            if (apk == null) throw new Exception("optional_root 폴더에서 KernelSU Next APK 파일을 찾지 못했습니다.");

            AppendLog("KernelSU Next 앱 설치 중: " + Path.GetFileName(apk));
            var r = RunProcess(GetAdbExe(), string.Format("install -r \"{0}\"", apk), _romDir, ct);
            AppendLog(r.Item2.Trim());
            if (r.Item1 != 0 || !r.Item2.Contains("Success"))
                throw new Exception("KernelSU Next APK 설치 실패:\n" + r.Item2);
            ShowMsg("KernelSU Next 관리 앱 설치가 완료되었습니다!\n\n※ 주의: 앱 홈 화면의 '직접 설치' 버튼은 절대 누르지 마세요.", "설치 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task PushOptionalRootModulesAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null) throw new Exception("ADB 연결된 태블릿이 없습니다.");
            string optDir = Path.Combine(_romDir, "optional_root");
            if (!Directory.Exists(optDir)) throw new Exception("optional_root 폴더가 없습니다.");

            var zips = Directory.GetFiles(optDir, "*.zip");
            if (zips.Length == 0) throw new Exception("전송할 모듈(.zip) 파일이 없습니다.");

            foreach (var z in zips)
            {
                string fn = Path.GetFileName(z);
                AppendLog("전송 중: " + fn + " -> /sdcard/Download/");
                var r = RunProcess(GetAdbExe(), string.Format("push \"{0}\" \"/sdcard/Download/{1}\"", z, fn), _romDir, ct);
                if (r.Item1 != 0) throw new Exception(fn + " 전송 실패: " + r.Item2);
            }
            ShowMsg("선택 모듈 파일들을 태블릿 Download 폴더로 전송했습니다!\n\nKernelSU Next 앱 → 모듈 탭 → 설치에서 필요한 모듈만 선택해 설치한 뒤 재부팅하세요.",
                "전송 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await Task.FromResult(0);
        }

        private async Task RebootNormalAsync(CancellationToken ct)
        {
            string dev = GetFirstAdbDevice(ct);
            if (dev == null) throw new Exception("ADB 연결된 태블릿이 없습니다.");
            RunProcess(GetAdbExe(), "reboot", _romDir, ct);
            AppendLog("태블릿 재부팅 명령을 전송했습니다.");
            await Task.FromResult(0);
        }
    }
}
