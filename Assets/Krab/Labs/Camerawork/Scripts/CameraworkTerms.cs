namespace Krab.Labs.Camerawork
{
    /// <summary>How much of the subject the frame holds.</summary>
    public enum ShotSize
    {
        Long = 0,
        Middle = 1,
        CloseUp = 2
    }

    /// <summary>Where the camera looks from.</summary>
    public enum ShotAngle
    {
        EyeLevel = 0,
        High = 1,
        Low = 2
    }

    /// <summary>How the camera moves, repeated back and forth (the orbit keeps going round).</summary>
    public enum CameraMove
    {
        None = 0,
        Pan = 1,
        Tilt = 2,
        Dolly = 3,
        Truck = 4,
        Crane = 5,
        Orbit = 6,
        Zoom = 7,
        DollyZoom = 8
    }

    /// <summary>Ways to join two shots, played as a repeating sequence.</summary>
    public enum CutSequence
    {
        None = 0,
        LongToCloseUp = 1,
        MatchCut = 2
    }

    /// <summary>The names and one-line explanations shown in the settings UI, in Japanese.</summary>
    public static class CameraworkTerms
    {
        public static readonly string[] Sizes = { "ロング（引き）", "ミドル", "アップ（寄り）" };

        public static readonly string[] SizeNotes =
        {
            "場所全体を写す。「ここはどこか」を伝える",
            "人や物と周りを半々に。状況を伝える",
            "一部を大きく写す。感情や細部を伝える"
        };

        public static readonly string[] Angles = { "目線の高さ", "俯瞰（上から）", "アオリ（下から）" };

        public static readonly string[] AngleNotes =
        {
            "自然で、日常的",
            "全体を見渡す。対象が小さく見える",
            "対象が大きく、強く見える"
        };

        public static readonly string[] Moves =
        {
            "なし", "パン", "ティルト", "ドリー", "トラック", "クレーン", "オービット", "ズーム", "ドリーズーム"
        };

        public static readonly string[] MoveNotes =
        {
            "カメラは止まっている",
            "その場で首を左右に振る",
            "その場で首を上下に振る",
            "カメラごと前後に移動する。歩いている感じが出る",
            "カメラごと左右に移動する。横に歩いている感じが出る",
            "上下に大きく移動する。持ち上がる、降りていく感じ",
            "対象の周りを回る。対象を立体的に見せる",
            "レンズで寄る・引く。移動とは違い、平面的に寄って見える",
            "前に進みながらズームで引く。背景だけがぐにゃっと伸びる、不安な効果"
        };

        public static readonly string[] Cuts = { "なし", "ロング→アップ", "マッチカット（木→柱）" };

        public static readonly string[] CutNotes =
        {
            "上の設定のまま撮り続ける",
            "場所を見せてから寄る、定番の順番",
            "形の似たもの同士でつなぐ。森の木からビルの柱へ。転換に最適"
        };

        public const string Handheld = "手持ち：揺れがある。臨場感や生々しさが出る";
    }
}
