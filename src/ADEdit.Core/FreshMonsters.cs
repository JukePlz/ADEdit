using System;
using System.Collections.Generic;
using System.Globalization;

namespace ADEdit.Core
{
    /// <summary>
    /// A species' freshly hatched level-1 record, as the game writes it when an egg hatches: record bytes 0x00-0x33
    /// and the default names.
    /// </summary>
    public sealed class FreshMonster
    {
        public FreshMonster(byte species, string internationalName, string japaneseName, string head)
        {
            Species = species;
            InternationalName = internationalName;
            JapaneseName = japaneseName;
            var bytes = new byte[HeadSize];
            for (int i = 0; i < HeadSize; i++) bytes[i] = byte.Parse(head.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            internationalHead = bytes;
        }

        /// <summary>Record bytes before the name (0x00-0x33), the same layout in every release.</summary>
        public const int HeadSize = 0x34;

        private readonly byte[] internationalHead;

        public byte Species { get; }
        /// <summary>The international default name (up to 5 characters).</summary>
        public string InternationalName { get; }
        /// <summary>The Japanese default name (up to 4 characters).</summary>
        public string JapaneseName { get; }

        public string DefaultName(SaveLayout layout) => layout.IsJapanese ? JapaneseName : InternationalName;

        /// <summary>
        /// Record bytes 0x00-0x33 for this release. They are the same in both releases except Zu's +0x16: 0x0C (flying +
        /// liftable) in the international release, 0x08 (liftable) in the Japanese one.
        /// </summary>
        public byte[] Head(SaveLayout layout)
        {
            var head = (byte[])internationalHead.Clone();
            if (layout.IsJapanese && Species == ZuSpecies) head[0x16] = 0x08;
            return head;
        }

        public const byte ZuSpecies = 38;
    }

    public static partial class MonsterDatabase
    {
        /// <summary>
        /// Freshly hatched records of every species that hatches from an egg (1 and 3-45; Kewne has no egg),
        /// as the game writes them on hatching.
        /// </summary>
        public static IReadOnlyList<FreshMonster> FreshMonsters { get; } = new[]
        {
            new FreshMonster(1, "HIKEW", "ハイキュ",
                "07070864780F03002E010100000000000001020100000400000000000000020000000000FF7807070F0F00000000000000000000"),
            new FreshMonster(3, "DRAGO", "ドラゴン",
                "0908044B460F030001010100000000000001020301000000000000000000020000000000FF4609080F0F00000000000000000000"),
            new FreshMonster(4, "KID", "キッズ",
                "0705054B3C0C020001010100000000000001000401010C00000000000000020000000000FF3C07050C0C00000000000000000000"),
            new FreshMonster(5, "IFRIT", "イーフリ",
                "060606465A09030004010100000000000001000501000000000000000000020000000000FF5A0606090900000000000000000000"),
            new FreshMonster(6, "FLAME", "フレイム",
                "050506505009020004010100000000000001020601010400000000000000020000000000FF500505090900000000000000000000"),
            new FreshMonster(7, "GRINE", "グリニュ",
                "06060646500A03000A010100000000000001000701000000000000000000020000000000FF5006060A0A00000000000000000000"),
            new FreshMonster(8, "GRIFF", "グリフォ",
                "06050550500902000A010100000000000001020801010800000000000000020000000000FF500605090900000000000000000000"),
            new FreshMonster(9, "SABER", "サーベル",
                "050505465A0A030011010100000000000001000902000000000000000000020000000000FF5A05050A0A00000000000000000000"),
            new FreshMonster(10, "SNOW", "サスカチ",
                "0505044B5A0A020011010100000000000001000A02010000000000000000020000000000FF5A05050A0A00000000000000000000"),
            new FreshMonster(11, "ASHRA", "アシュラ",
                "060505465009030014010100000000000001000B02000000000000000000020000000000FF500605090900000000000000000000"),
            new FreshMonster(12, "ARAN", "アラクネ",
                "060505464609020014010100000000000001020C02010800000000000000020000000000FF460605090900000000000000000000"),
            new FreshMonster(13, "BATTN", "バトニュ",
                "07060546460A03001A010100000000000001000D42000000000000000000020000000000FF4607060A0A00000000000000000000"),
            new FreshMonster(14, "NYUEL", "ニュエル",
                "04050850500A02001A010100000000000001000E42010000000000000000020000000000FF5004050A0A00000000000000000000"),
            new FreshMonster(15, "DEATH", "デスゲイ",
                "06050646500803002A020100000000000001000F04010400000000000000020000000000FF500605080800000000000000000000"),
            new FreshMonster(16, "CLOWN", "カゼキリ",
                "06050646500802002A020100000000000001001004010C00000000000000020000000000FF500605080800000000000000000000"),
            new FreshMonster(17, "UNIVE", "ユニバン",
                "06060746500A030021010100000000000001001114000400000000000000020000000000FF5006060A0A00000000000000000000"),
            new FreshMonster(18, "UNICO", "ユニシャ",
                "050507465009020021010100000000000001021214010800000000000000020000000000FF500505090900000000000000000000"),
            new FreshMonster(19, "METAL", "メタル",
                "06080446500A030024010100000000000001001304000000000000000000020000000000FF5006080A0A00000000000000000000"),
            new FreshMonster(20, "BLOCK", "マテリア",
                "06080346500A020024010100000000000001001404000000000000000000020000000000FF5006080A0A00000000000000000000"),
            new FreshMonster(21, "PULUN", "プルンパ",
                "040404322808010000000000000000000001021502010800000000000000020000000000FF280404080800000000000000000000"),
            new FreshMonster(22, "TROLL", "トロル",
                "0405053C3C06040000000000000000000001021601010800000000000000020000000000FF3C0405060600000000000000000000"),
            new FreshMonster(23, "NOISE", "ノイズ",
                "060505414609030000000000000000000001021784010000000000000000020000000000FF460605090900000000000000000000"),
            new FreshMonster(24, "U-BOA", "サブマリ",
                "0605053C5009020000000000000000000001021802010800000000000000020000000000FF500605090900000000000000000000"),
            new FreshMonster(25, "BALOO", "バルーン",
                "060506504608020000000000000000000001021901010400000000000000020000000000FF460605080800000000000000000000"),
            new FreshMonster(26, "DREAM", "ナイメア",
                "0305043C4608020000000000000000000001021A04030800000000000000020000000000FF460305080800000000000000000000"),
            new FreshMonster(27, "BLUME", "ブルーメ",
                "050405465009020000000000000000000001021B02010000000000000000020000000000FF500504090900000000000000000000"),
            new FreshMonster(28, "VOLCA", "ボルカノ",
                "040505465009020000000000000000000001001C01010800000000000000020000000000FF500405090900000000000000000000"),
            new FreshMonster(29, "CYCLO", "サイクロ",
                "0505053C5009020000000000000000000001001D04010400000000000000020000000000FF500505090900000000000000000000"),
            new FreshMonster(30, "MANEV", "マネーバ",
                "0506053C460A020000000000000000000001001E02000000000000000000020000000000FF4605060A0A00000000000000000000"),
            new FreshMonster(31, "BARON", "バロン",
                "0504055A3C06040000000000000000000001001F01010800000000000000020000000000FF3C0504060600000000000000000000"),
            new FreshMonster(32, "PICKE", "スベニア",
                "030408554108020000000000000000000001022004010800000000000000020000000000FF410304080800000000000000000000"),
            new FreshMonster(33, "KRAKE", "クラケン",
                "060605504608010000000000000000000001002102000400000000000000020000000000FF460606080800000000000000000000"),
            new FreshMonster(34, "WEADO", "ガデアン",
                "060505465009010000000000000000000001002201000000000000000000020000000000FF500605090900000000000000000000"),
            new FreshMonster(35, "STEAL", "ソイル",
                "0405043C5008030000000000000000000001002304010800000000000000020000000000FF500405080800000000000000000000"),
            new FreshMonster(36, "VIPER", "バイパー",
                "060506465009030000000000000000000001002402010800000000000000020000000000FF500605090900000000000000000000"),
            new FreshMonster(37, "NAPLA", "ナプラス",
                "0606053C500B030000000000000000000001002501010000000000000000020000000000FF5006060B1600000000000000000000"),
            new FreshMonster(38, "ZU", "ズー",
                "06050750500A020000000000000000000001002624010C00000000000000020000000000FF5006050A0A00000000000000000000"),
            new FreshMonster(39, "MANDA", "マンダラ",
                "06060550550B030000000000000000000001002702010000000000000000020000000000FF5506060B0B00000000000000000000"),
            new FreshMonster(40, "KILLE", "キラー",
                "080505503C0A030000000000000000000001002801000000000000000010020000000000FF3C08050A0A00000000000000000000"),
            new FreshMonster(41, "GARUD", "ガルーダ",
                "0505063C500A020000000000000000000001002904010C00000000000000020000000000FF5005050A0A00000000000000000000"),
            new FreshMonster(42, "GLACY", "グレイシ",
                "05060555500A020000000000000000000001002A02000000000000000000020000000000FF5005060A0A00000000000000000000"),
            new FreshMonster(43, "TYRAN", "ベヒモス",
                "06060541460A030000000000000000000001002B01010800000000000000020000000000FF4606060A0A00000000000000000000"),
            new FreshMonster(44, "GOLEM", "ゴーレム",
                "070A0446460E030000000000000000000001002C04000000000000000000020000000000FF46070A0E0E00000000000000000000"),
            new FreshMonster(45, "MAX", "グラモン",
                "080904505010040000000000000000000001002D01000000000000000000020000000000FF500809101000000000000000000000"),
        };

        public static FreshMonster? FindFreshMonster(byte species)
        {
            foreach (var m in FreshMonsters)
                if (m.Species == species) return m;
            return null;
        }
    }
}
