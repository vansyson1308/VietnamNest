using VietnamNest.Shop.Pricing;

namespace VietnamNest.Shop.Signs;

/// <summary>The kinds of sign Vietnamese shops build most, as a starting point for the shop's own.</summary>
public static class SignConstructions
{
    /// <summary>Play left all round an acrylic face inside metal sides, so it drops in without forcing.</summary>
    public const double FacePlayMm = 0.3;

    /// <summary>Play left all round a back panel inside the sides.</summary>
    public const double BackPlayMm = 0.5;

    /// <summary>How far acrylic reaches behind a cut-out panel, for glue.</summary>
    public const double DiffuserOverlapMm = 12;

    /// <summary>Width of the metal ring round an acrylic face.</summary>
    public const double RimMm = 8;

    // Narrower strokes take no LED module and no bent side.
    private const double NarrowestRaised = 15;

    /// <summary>
    /// The eight usual constructions. Parts inside metal sides are cut smaller by the play plus the side's
    /// own thickness, which comes from the price book when it has that material.
    /// </summary>
    public static IReadOnlyList<SignConstruction> Defaults(PriceBook? prices = null) =>
    [
        AcrylicOnFormex(),
        AcrylicOnAluminum(prices),
        StainlessWithAcrylicFace(prices),
        HaloStainless(prices),
        UnlitMetal(),
        AcrylicOnCore(),
        CutOutPanel(),
        FlatCut(),
    ];

    private static SignConstruction AcrylicOnFormex() => new()
    {
        Id = "mica-sang-formex",
        Name = "Mica sáng mặt, chân formex",
        Description = "Mặt mica sữa, thành và đáy formex, LED bên trong; rẻ, hợp biển trong nhà hoặc dưới mái che.",
        Layers =
        [
            new() { Role = LayerRole.Face, MaterialId = "mica-sua-3" },
            new() { Role = LayerRole.Back, MaterialId = "formex-5" },
        ],
        ReturnMaterialId = "thanh-formex-5",
        Lighting = Lighting.Front,
        MinimumStrokeMm = NarrowestRaised,
    };

    private static SignConstruction AcrylicOnAluminum(PriceBook? prices)
    {
        var wall = ReturnStock.ThicknessOf("thanh-nhom-0.6", prices);
        return new()
        {
            Id = "mica-sang-nhom",
            Name = "Mica sáng mặt, hông nhôm",
            Description = "Mặt mica sữa lọt trong thành nhôm cuộn, LED bên trong; gọn và bền ngoài trời.",
            Layers =
            [
                new() { Role = LayerRole.Face, MaterialId = "mica-sua-3", OffsetMm = -(wall + FacePlayMm) },
                new() { Role = LayerRole.Back, MaterialId = "formex-5", OffsetMm = -(wall + BackPlayMm) },
            ],
            ReturnMaterialId = "thanh-nhom-0.6",
            Lighting = Lighting.Front,
            MinimumStrokeMm = NarrowestRaised,
        };
    }

    private static SignConstruction StainlessWithAcrylicFace(PriceBook? prices)
    {
        var wall = ReturnStock.ThicknessOf("thanh-inox-0.6", prices);
        return new()
        {
            Id = "inox-mat-mica",
            Name = "Inox mặt mica, lọng viền",
            Description = "Viền và thành inox hàn liền, mica sữa lọt lòng, LED sáng mặt; sang và bền, giá cao.",
            Layers =
            [
                new() { Role = LayerRole.Rim, MaterialId = "inox-304-0.6", RimWidthMm = RimMm },
                new() { Role = LayerRole.Face, MaterialId = "mica-sua-3", OffsetMm = -(wall + FacePlayMm) },
                new() { Role = LayerRole.Back, MaterialId = "formex-5", OffsetMm = -(wall + BackPlayMm) },
            ],
            ReturnMaterialId = "thanh-inox-0.6",
            Lighting = Lighting.Front,
            MinimumStrokeMm = 2 * RimMm + 9,
        };
    }

    private static SignConstruction HaloStainless(PriceBook? prices)
    {
        var wall = ReturnStock.ThicknessOf("thanh-inox-0.6", prices);
        return new()
        {
            Id = "inox-hat-chan",
            Name = "Inox hắt chân",
            Description = "Mặt và thành inox kín, đáy mica trong, LED hắt ra tường; chữ gắn cách tường 25 mm.",
            Layers =
            [
                new() { Role = LayerRole.Face, MaterialId = "inox-304-0.6" },
                new()
                {
                    Role = LayerRole.Back,
                    MaterialId = "mica-trong-3",
                    OffsetMm = -(wall + BackPlayMm),
                    Mirrored = true,
                },
            ],
            ReturnMaterialId = "thanh-inox-0.6",
            Lighting = Lighting.Halo,
            StandoffMm = 25,
            MinimumStrokeMm = NarrowestRaised,
        };
    }

    private static SignConstruction UnlitMetal() => new()
    {
        Id = "ton-khong-den",
        Name = "Tôn hoặc inox không đèn",
        Description = "Mặt và thành kim loại hàn kín, sơn sau khi hàn; dùng khi biển đã có đèn rọi.",
        Layers = [new() { Role = LayerRole.Face, MaterialId = "ton-1.0" }],
        ReturnMaterialId = "thanh-ton-1.0",
        MinimumStrokeMm = NarrowestRaised,
    };

    private static SignConstruction AcrylicOnCore() => new()
    {
        Id = "mica-formex",
        Name = "Mica dán formex, không đèn",
        Description = "Mica màu dán lên lõi formex 10 mm cắt trùng biên; nhanh, rẻ, hợp chữ nhỏ.",
        Layers =
        [
            new() { Role = LayerRole.Face, MaterialId = "mica-mau-2" },
            new() { Role = LayerRole.Core, MaterialId = "formex-10" },
        ],
        MinimumStrokeMm = 5,
    };

    private static SignConstruction CutOutPanel() => new()
    {
        Id = "alu-khoet",
        Name = "Alu khoét, độn mica",
        Description = "Khoét chữ trên tấm alu, dán mica sữa phía sau, LED trong hộp; mặt phẳng, dễ lau.",
        Layers =
        [
            new() { Role = LayerRole.Panel, MaterialId = "alu-3" },
            new() { Role = LayerRole.Diffuser, MaterialId = "mica-sua-3", OffsetMm = DiffuserOverlapMm },
        ],
        Lighting = Lighting.Front,
        IsPanel = true,
        MinimumStrokeMm = 5,
    };

    private static SignConstruction FlatCut() => new()
    {
        Id = "cat-phang",
        Name = "Chữ cắt phẳng một lớp",
        Description = "Cắt đứt từ một tấm, không thành, không đèn; đổi vật liệu tuỳ đơn.",
        Layers = [new() { Role = LayerRole.Face, MaterialId = "mica-mau-2" }],
        MinimumStrokeMm = 3,
    };
}
