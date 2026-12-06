using System;
using System.Collections.Generic;
using System.Text;

namespace ADEdit.Core
{
    /// <summary>
    /// Monster names: up to 6 characters, stored as 2-byte Shift-JIS full-width characters in a 12-byte field,
    /// zero-padded. Only characters available in the game's rename screen are accepted.
    /// </summary>
    public static partial class MonsterName
    {
        public const int MaxLength = 6;
        public const int FieldSize = MaxLength * 2;

        private static readonly Dictionary<char, ushort> encode = new Dictionary<char, ushort>();
        private static readonly Dictionary<ushort, char> decode = new Dictionary<ushort, char>();

        static MonsterName()
        {
            for (char c = 'A'; c <= 'Z'; c++) Add(c, (ushort)(0x8260 + (c - 'A')));
            for (char c = 'a'; c <= 'z'; c++) Add(c, (ushort)(0x8281 + (c - 'a')));
            for (char c = '0'; c <= '9'; c++) Add(c, (ushort)(0x824F + (c - '0')));
            Add(' ', 0x8140);

            //Symbols page of the rename screen, with the codes the rename screen writes. "\" is 0x818F (Shift-JIS yen,
            //drawn as a backslash by the game font), not 0x815F. "`" is 0x8165 and ♪ is 0x8774 (NEC row 13, like ♥;
            //Shift-JIS 0x81F4 is drawn as a heart). The "×" between ")" and "+" is 0x8196 (Shift-JIS asterisk, drawn as a
            //cross by the game font): the editor takes it as "*"; the last-row "X" stays "×" (0x817E).
            Add('!', 0x8149); Add('"', 0x8168); Add('#', 0x8194); Add('$', 0x8190); Add('%', 0x8193);
            Add('&', 0x8195); Add('\'', 0x8166); Add('(', 0x8169); Add(')', 0x816A); Add('×', 0x817E);
            Add('+', 0x817B); Add(',', 0x8143); Add('-', 0x817C); Add('.', 0x8144); Add('/', 0x815E);
            Add(':', 0x8146); Add(';', 0x8147); Add('<', 0x8183); Add('=', 0x8181); Add('>', 0x8184);
            Add('?', 0x8148); Add('@', 0x8197); Add('[', 0x816D); Add('\\', 0x818F); Add(']', 0x816E);
            Add('^', 0x814F); Add('_', 0x8151); Add('`', 0x8165); Add('{', 0x816F); Add('|', 0x8162);
            Add('}', 0x8170); Add('~', 0x8160); Add('○', 0x819B); Add('△', 0x81A2);
            Add('□', 0x81A0); Add('♥', 0x879B); Add('♪', 0x8774); Add('*', 0x8196);

            //Japanese release (display only: its rename screen isn't mapped): hiragana, katakana, the long vowel mark,
            //the middle dot and the card title's town / tower marks.
            for (int lo = 0x9F; lo <= 0xF1; lo++) Decodable((char)(0x3041 + lo - 0x9F), (ushort)(0x8200 | lo));
            for (int lo = 0x40; lo <= 0x96; lo++)
                if (lo != 0x7F) Decodable((char)(0x30A1 + lo - 0x40 - (lo > 0x7F ? 1 : 0)), (ushort)(0x8300 | lo));
            Decodable('ー', 0x815B); Decodable('・', 0x8145); Decodable('街', 0x8A58); Decodable('塔', 0x9383);

            BuildJapanese();
        }

        private static void Decodable(char c, ushort code)
        {
            if (!decode.ContainsKey(code)) decode[code] = c;
        }

        private static void Add(char c, ushort code)
        {
            encode[c] = code;
            if (!decode.ContainsKey(code)) decode[code] = c;
        }

        public static bool IsAllowed(char c) => encode.ContainsKey(c);

        /// <summary>Checks a name for the editor; returns null when valid, otherwise a reason.</summary>
        public static string? Validate(string name)
        {
            if (string.IsNullOrEmpty(name)) return "The name can't be empty.";
            if (name.Length > MaxLength) return $"The name can be at most {MaxLength} characters.";
            foreach (char c in name)
                if (!IsAllowed(c)) return $"'{c}' can't be used in a monster name.";
            return null;
        }

        public static byte[] Encode(string name)
        {
            string? error = Validate(name);
            if (error != null) throw new ArgumentException(error, nameof(name));

            var field = new byte[FieldSize];
            for (int i = 0; i < name.Length; i++)
            {
                ushort code = encode[name[i]];
                field[i * 2] = (byte)(code >> 8);
                field[i * 2 + 1] = (byte)code;
            }
            return field;
        }

        /// <summary>Decodes up to the first 0x00; unknown codes are shown as "?".</summary>
        public static string Decode(byte[] field, int offset = 0, int maxLength = MaxLength)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < maxLength; i++)
            {
                byte hi = field[offset + i * 2];
                if (hi == 0) break;
                ushort code = (ushort)(hi << 8 | field[offset + i * 2 + 1]);
                sb.Append(decode.TryGetValue(code, out char c) ? c : '?');
            }
            return sb.ToString().TrimEnd(' ');
        }
    }
}
