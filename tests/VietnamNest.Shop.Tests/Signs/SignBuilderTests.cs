using System.Text.RegularExpressions;
using Clipper2Lib;
using VietnamNest.Shop.Cutting;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Shapes;
using VietnamNest.Shop.Signs;
using Xunit.Abstractions;

namespace VietnamNest.Shop.Tests.Signs;

public class SignBuilderTests(ITestOutputHelper output)
{
    [Fact]
    public void Build_KeepsEveryLayerTheSameDistanceFromTheLetter()
    {
        // A star shrinks unevenly at its points, so its parts cannot be put back by their middle.
        foreach (var (name, draw) in SignSamples.Letters.Where(letter => letter.Name != "*"))
        {
            var shape = draw(400);
            foreach (var kind in SignConstructions.Defaults().Where(kind => !kind.IsPanel))
            {
                var build = Build(kind.Id, 400, (name, shape));
                foreach (var (layer, code) in kind.Layers.Select(layer => (layer, CodeOf(layer.Role))))
                {
                    if (layer.Role == LayerRole.Rim)
                        CheckRim(shape, build.Parts.Where(part => part.Id.Contains(code)).ToList(), layer.RimWidthMm);
                    else
                        CheckInset(layer.Mirrored ? shape.Mirror() : shape, PartOf(build, code).Shape, -layer.OffsetMm);
                }
            }
        }
    }

    [Fact]
    public void Build_MirrorsTheBackOfAHaloLetter()
    {
        var build = Build("inox-hat-chan", 400, ("L", SignSamples.L(400)));
        var (face, back) = (PartOf(build, "-M"), PartOf(build, "-D"));
        Assert.True(face.Shape.Contains(10, 390));
        Assert.False(back.Shape.Contains(10, 390));
        Assert.True(back.Shape.Contains(back.Shape.MaxX - 10, 390));
        Assert.Equal(Lighting.Halo, build.Spec.Construction.Lighting);
        Assert.NotEmpty(build.Leds!.Positions);
        Assert.All(back.Marks.SelectMany(mark => mark.Points), at => Assert.True(back.Shape.Contains(at.x, at.y)));
    }

    [Fact]
    public void Build_CutsEqualLettersFromOneDrawing()
    {
        var build = Build("mica-formex", 300, ("O", SignSamples.O(300)), ("I", SignSamples.I(300)),
            ("O", SignSamples.O(300)));
        Assert.Equal(4, build.Parts.Count);
        Assert.Equal(2, build.Parts.Single(part => part.Name == "Mặt chữ O").Quantity);
        Assert.Equal(1, build.Parts.Single(part => part.Name == "Lõi chữ I").Quantity);
        Assert.Equal(build.Parts.Count, build.Parts.Select(part => part.Id).Distinct().Count());
    }

    [Fact]
    public void Build_JoinsEqualShapesOfDifferentLetters()
    {
        var mark = Region.Rectangle(40, 330, 60, 40);
        var build = SignBuilder.Build(SignSamples.Spec("mica-formex"),
            SignSamples.Row(300, ("É", SignSamples.E(300).Union(mark)), ("Í", SignSamples.I(300).Union(mark))),
            SignSamples.Prices, [["thân chữ", "dấu sắc"], ["thân chữ", "dấu sắc"]]);
        var part = Assert.Single(build.Parts, part => part.Name == "Mặt chữ É, dấu sắc; chữ Í, dấu sắc");
        Assert.Equal(2, part.Quantity);
        Assert.Contains(build.Parts, part => part.Name == "Mặt chữ É, thân chữ");
    }

    [Fact]
    public void Build_MakesSidesAsLongAsTheMiddleOfTheWall()
    {
        var ring = Region.Rectangle(0, 0, 300, 300).Subtract(Region.Rectangle(100, 100, 100, 100));
        var build = Build("mica-sang-nhom", 300, ("O", ring));
        var outer = build.Returns.Single(strip => strip.Name == "Thành chữ O, vòng ngoài");
        var counter = build.Returns.Single(strip => strip.Name == "Thành chữ O, lòng chữ");
        // The middle of a 0.6 mm wall is a square 299.4 on a side, and 100.6 round the counter.
        // The end laps 15 mm over the start, folded round the same corner.
        Assert.Equal(4 * 299.4 + 15, outer.LengthMm, 2);
        Assert.Equal(4 * 100.6 + 15, counter.LengthMm, 2);
        Assert.Equal(15, outer.JoinMm);
        Assert.Equal(new[] { 299.4, 598.8, 898.2, 1197.6 }, outer.Bends.Select(bend => Math.Round(bend.AtMm, 2)));
        Assert.All(outer.Bends, bend => Assert.Equal(90, bend.Degrees, 3));
        Assert.All(counter.Bends, bend => Assert.Equal(-90, bend.Degrees, 3));
        Assert.DoesNotContain(build.Parts, part => part.Name.StartsWith("Thành"));
    }

    [Fact]
    public void Build_MarksNoBendOnACurve()
    {
        var build = Build("mica-sang-nhom", 400, ("O", SignSamples.O(400)));
        Assert.All(build.Returns, strip => Assert.Empty(strip.Bends));
        Assert.Equal(Math.PI * 399.4 + 15, build.Returns[0].LengthMm, 0);
        var bends = Build("mica-sang-nhom", 400, ("S", SignSamples.S(400))).Returns.Single().Bends;
        Assert.Equal(4, bends.Count);
    }

    [Fact]
    public void Build_SplitsLongSheetStripsWithAnOverlap()
    {
        var build = Build("inox-mat-mica", 1900, ("I", SignSamples.I(1900)));
        var strips = build.Parts.Where(part => part.Name.StartsWith("Thành")).ToList();
        Assert.Equal(2, strips.Count);
        Assert.All(strips, strip => Assert.InRange(strip.Shape.Width, 100, 2400));
        Assert.All(strips, strip => Assert.Equal(build.ReturnDepthMm, strip.Shape.Height, 3));
        Assert.Equal(2 * (1900 + 380) - 4 * 0.6 + 15, strips.Sum(strip => strip.Shape.Width), 2);
        Assert.Equal(build.ReturnLengthMm, strips.Sum(strip => strip.Shape.Width), 2);
        Assert.Equal(3, build.Returns.Sum(strip => strip.Bends.Count));
        // The first length laps over the second; cut off, the two are as long as the wall.
        Assert.Equal(new[] { 15.0, 0 }, build.Returns.Select(strip => strip.JoinMm));
    }

    // The cut between stem and diagonal ends in a tip thinner than any grid, which was taken for a stroke of 9 mm.
    [Fact]
    public void Build_SeesNoHairlineInABoldN()
    {
        var bold = Region.From([new PathD([new(0, 0), new(46, 0), new(46, 147), new(45, 175), new(43, 193),
            new(152, 0), new(214, 0), new(214, 250), new(167, 250), new(167, 100), new(168, 79), new(170, 56),
            new(60, 250), new(0, 250)])]);
        for (var height = 200; height <= 500; height += 10)
        {
            var letter = bold.Scale(height / 250.0);
            var notices = Build("mica-sang-formex", height, ("N", letter)).Notices;
            Assert.DoesNotContain(notices, notice => notice.Text.Contains("nét chỉ rộng"));
        }
    }

    [Fact]
    public void Build_TellsOfAThinStripBetweenTwoRoundOpenings()
    {
        var round = Region.Circle(150, 150, 150);
        var notices = Build("alu-khoet", 300, ("OO", round.Union(round.Move(301.4, 0)))).Notices;
        Assert.Contains(notices, notice => notice.Text.Contains("tấm nền giữa hai nét chữ chỉ còn 1.4 mm"));
        Assert.DoesNotContain(Build("alu-khoet", 300, ("OO", round.Union(round.Move(306, 0)))).Notices,
            notice => notice.Text.Contains("tấm nền giữa hai nét chữ"));
    }

    [Fact]
    public void Build_AdvisesOnAThinStripByWhereItIs()
    {
        var stem = Region.Rectangle(0, 0, 60, 300);
        var notched = stem.Union(stem.Move(63, 0)).Union(Region.Rectangle(0, 0, 123, 60));
        Assert.Equal("Làm chữ to hơn hoặc đổi font.", AdviceOf(new SignArtwork([Glyph(notched, 0)])));
        Assert.Equal("Giãn chữ ra hoặc làm chữ to hơn.",
            AdviceOf(new SignArtwork([Glyph(stem, 0), Glyph(stem, 63)])));

        static SignGlyph Glyph(Region shape, double x) =>
            new() { Text = "U", Shape = shape.Move(x, 0), HeightMm = 300 };

        static string AdviceOf(SignArtwork artwork) => SignBuilder
            .Build(SignSamples.Spec("alu-khoet"), artwork, SignSamples.Prices).Notices
            .Select(notice => notice.Text).Single(text => text.Contains("tấm nền giữa hai nét")).Split("gãy. ")[1];
    }

    // A letter of a serif font: modules fit the stems, no wall fits the hairline between them.
    [Fact]
    public void Build_TellsOfAHairlineInALetterThatIsPartlyLit()
    {
        var letter = Region.UnionAll([Region.Rectangle(0, 0, 50, 300), Region.Rectangle(150, 0, 50, 300),
            Region.Rectangle(40, 150, 120, 2.4)]);
        var notices = Build("mica-sang-formex", 300, ("H", letter)).Notices;
        var stroke = Assert.Single(notices, notice => notice.Text.Contains("nét chỉ rộng 2.4 mm"));
        Assert.Contains("Chữ phải cao từ 1880 mm", stroke.Text);
        Assert.DoesNotContain(notices, notice => notice.Text.Contains("họn LED") || notice.Text.Contains("ùng module"));
    }

    [Theory]
    [InlineData(1900)]
    [InlineData(2040)]
    [InlineData(2900)]
    public void Build_SplitsALongSideIntoLengthsAWorkerCanHandle(double height)
    {
        var strips = Build("inox-mat-mica", height, ("I", SignSamples.I(height))).Returns;
        var wall = 2 * (height + 0.2 * height) - 4 * 0.6;
        Assert.Equal(Math.Ceiling((wall - 15) / (2400 - 15)), strips.Count);
        Assert.Equal(wall, strips.Sum(strip => strip.LengthMm - strip.JoinMm), 2);
        Assert.All(strips, strip => Assert.InRange(strip.LengthMm, 800, 2400));
    }

    [Fact]
    public void Build_SharesNoDrawingBetweenPiecesThatDifferMoreThanTheCutMay()
    {
        var square = Region.Rectangle(0, 0, 40, 40);
        var clipped = Region.From([[new(0, 0), new(40, 0), new(40, 39.94), new(39.94, 40), new(0, 40)]]);
        Assert.Equal(square.Area, clipped.Area, 2);
        Assert.False(PieceGroup.AreSame(square, clipped));
        Assert.True(PieceGroup.AreSame(square, Region.Rectangle(0.005, 0, 40, 40.005)));
    }

    [Fact]
    public void Build_EngravesInsideThePartAndNeverOnALitFace()
    {
        var build = Build("mica-sang-nhom", 400, ("E", SignSamples.E(400)), ("S", SignSamples.S(400)));
        foreach (var part in build.Parts)
        {
            Assert.All(part.Marks.SelectMany(mark => mark.Points), at => Assert.True(part.Shape.Contains(at.x, at.y)));
            Assert.Equal(part.Name.StartsWith("Đáy"), part.Marks.Count > 0);
        }
        var back = build.Parts.Single(part => part.Name == "Đáy chữ E");
        var modules = build.Leds!.Positions.Count(position => position.Glyph == 0);
        Assert.Equal(2 * modules + EngravedText.Draw("1-1-D", 0, 0, 10).Count, back.Marks.Count);
    }

    [Theory]
    [InlineData("ton-khong-den", 300, null)]
    [InlineData("ton-khong-den", 500, "ton-1.2")]
    [InlineData("ton-khong-den", 900, "ton-1.5")]
    [InlineData("mica-sang-formex", 900, null)]
    [InlineData("mica-sang-formex", 1200, "mica-sua-5")]
    [InlineData("inox-hat-chan", 1200, null)]
    public void Build_AsksForAThickerFrontOnLargeLetters(string kind, double height, string? better)
    {
        var prices = SamplePrices.Create();
        var artwork = SignSamples.Row(height, ("O", SignSamples.O(height)));
        var build = SignBuilder.Build(SignSamples.Spec(kind), artwork, prices);
        var notice = build.Notices.SingleOrDefault(notice => notice.Text.Contains("dễ võng"));
        if (better is null)
        {
            Assert.Null(notice);
            return;
        }
        Assert.Contains(prices.Material(better)!.Name, notice!.Text);
        var spec = SignSamples.Spec(kind);
        var thick = spec with
        {
            Construction = spec.Construction with
            {
                Layers = [spec.Construction.Layers[0] with { MaterialId = better }, .. spec.Construction.Layers.Skip(1)],
            },
        };
        Assert.DoesNotContain(SignBuilder.Build(thick, artwork, prices).Notices,
            other => other.Text.Contains("dễ võng"));
    }

    [Theory]
    [InlineData(180, 30)]
    [InlineData(300, 50)]
    [InlineData(450, 60)]
    [InlineData(800, 80)]
    [InlineData(1000, 100)]
    public void Build_ChoosesTheUsualDepth(double height, double depth) =>
        Assert.Equal(depth, Build("mica-sang-formex", height, ("I", SignSamples.I(height))).ReturnDepthMm);

    [Fact]
    public void Build_ChoosesAHeightThatIsSoldAsCoil()
    {
        Assert.Equal(40, Build("mica-sang-nhom", 180, ("I", SignSamples.I(180))).ReturnDepthMm);
        var tall = Build("mica-sang-nhom", 2000, ("I", SignSamples.I(2000)));
        Assert.Equal(100, tall.ReturnDepthMm);
        Assert.Contains(tall.Notices, notice => notice.Level == NoticeLevel.Info && notice.Text.Contains("cắt từ tấm"));
        var odd = SignBuilder.Build(SignSamples.Spec("mica-sang-nhom") with { ReturnDepthMm = 45 },
            SignSamples.Row(300, ("I", SignSamples.I(300))), SignSamples.Prices);
        Assert.Contains(odd.Notices, notice => notice.Text.Contains("không có bản cao 45 mm"));
    }

    [Fact]
    public void Build_SaysHowTallASmallAccentMustBe()
    {
        // A mark 9 mm wide on a 300 mm letter.
        var mark = Region.Rectangle(0, 320, 100, 9);
        var build = WithMark(1);
        var notice = Assert.Single(build.Notices, notice => notice.Text.StartsWith("Dấu huyền của chữ È"));
        Assert.Equal(NoticeLevel.Warning, notice.Level);
        Assert.Contains("chỉ rộng 9 mm, không đặt được LED", notice.Text);
        Assert.Contains("cắt dấu đặc không đèn", notice.Text);
        Assert.Equal(new[] { 0 }, notice.Glyphs);
        Assert.True(build.CanBuild);
        var needed = build.Letters[0].Pieces.Single(piece => piece.Name == "dấu huyền").SmallestHeightMm!.Value;
        output.WriteLine(notice.Text);
        Assert.Contains($"cao từ {needed:0} mm", notice.Text);
        Assert.DoesNotContain(WithMark(needed / 300).Notices, notice => notice.Level != NoticeLevel.Info);
        Assert.Contains(WithMark((needed - 40) / 300).Notices, notice => notice.Text.StartsWith("Dấu huyền"));

        SignBuild WithMark(double scale) => SignBuilder.Build(SignSamples.Spec("mica-sang-nhom"),
            SignSamples.Row(300 * scale, ("È", SignSamples.E(300).Union(mark).Scale(scale))), SignSamples.Prices,
            [["thân chữ", "dấu huyền"]]);
    }

    [Fact]
    public void Build_SaysTheSameTroubleOfManyLettersOnce()
    {
        var thin = Region.Rectangle(0, 0, 10, 300);
        var build = Build("mica-sang-nhom", 300, ("I", thin), ("L", thin.Union(Region.Rectangle(0, 0, 90, 10))),
            ("E", SignSamples.E(300)));
        var notice = Assert.Single(build.Notices, notice => notice.Level == NoticeLevel.Problem);
        Assert.StartsWith("Chữ I, L quá nhỏ, module LED 75 × 12 mm không nằm lọt.", notice.Text);
        Assert.Equal([0, 1], notice.Glyphs);
    }

    [Fact]
    public void Build_LightsACutOutPanelInStraightRows()
    {
        var build = Build("alu-khoet", 300, ("S", SignSamples.S(300)), ("E", SignSamples.E(300)));
        var (leds, pitch) = (build.Leds!.Positions, build.Leds.PitchMm);
        Assert.All(leds, led => Assert.Equal(0, led.Radians));
        var rows = leds.Select(led => Math.Round(led.Y, 3)).Distinct().Order().ToList();
        Assert.All(rows.Zip(rows.Skip(1)), pair => Assert.Equal(pitch, pair.Second - pair.First, 2));
        foreach (var at in Ruler.AlongEdges(build.Artwork.Outline, 10))
            Assert.Contains(leds, led => Math.Pow(led.X - at.x, 2) + Math.Pow(led.Y - at.y, 2) < 0.64 * pitch * pitch);
        // Rows are wired there and back, never from the end of one to the start of the next.
        Assert.All(leds.Zip(leds.Skip(1)).Where(pair => pair.First.Y != pair.Second.Y),
            pair => Assert.InRange(Math.Abs(pair.First.X - pair.Second.X), 0, 2 * pitch));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(30)]
    [InlineData(200)]
    public void Build_KeepsModulesInsideATightBoxAndStillLightsEveryLetter(double margin)
    {
        var artwork = SignSamples.Row(300, ("S", SignSamples.S(300)), ("E", SignSamples.E(300)));
        var size = (Width: artwork.WidthMm + 2 * margin, Height: artwork.HeightMm + 2 * margin);
        var build = SignBuilder.Build(SignSamples.Spec("alu-khoet") with
        {
            Panel = new PanelSpec(size.Width, size.Height, "alu-3"),
        }, artwork, SignSamples.Prices);
        Assert.All(build.Leds!.Positions, led =>
        {
            Assert.InRange(led.X, 37.5 + 8 - margin - 0.01, artwork.WidthMm + margin - 45.5 + 0.01);
            Assert.InRange(led.Y, 6 + 8 - margin - 0.01, artwork.HeightMm + margin - 14 + 0.01);
        });
        foreach (var at in Ruler.AlongEdges(artwork.Outline, 10))
            Assert.Contains(build.Leds.Positions, led => Math.Pow(led.X - at.x, 2) + Math.Pow(led.Y - at.y, 2) < 4100);
        Assert.DoesNotContain(build.Notices, notice => notice.Text.Contains("sẽ tối"));
    }

    [Fact]
    public void Build_RefusesLettersTooSmallForLight()
    {
        var build = Build("mica-sang-nhom", 60, ("I", SignSamples.I(60)));
        Assert.False(build.CanBuild);
        Assert.Contains(build.Notices, notice => notice.Level == NoticeLevel.Problem
            && notice.Text.StartsWith("Chữ I"));
        Assert.Empty(build.Leds!.Positions);
    }

    [Fact]
    public void Build_ReportsFacesThatVanishOrBreak()
    {
        var spec = SignSamples.Spec("mica-formex");
        var inset = spec with
        {
            Construction = spec.Construction with
            {
                Layers = [new() { Role = LayerRole.Face, MaterialId = "mica-mau-2", OffsetMm = -4 }],
                MinimumStrokeMm = 0,
            },
        };
        var thin = SignBuilder.Build(inset, SignSamples.Row(300, ("I", Region.Rectangle(0, 0, 6, 300))),
            SignSamples.Prices);
        Assert.Empty(thin.Parts);
        Assert.Contains(thin.Notices, notice => notice.Level == NoticeLevel.Problem && notice.Text.Contains("mất hẳn"));
        var waisted = Region.Rectangle(0, 0, 100, 100).Union(Region.Rectangle(0, 200, 100, 100))
            .Union(Region.Rectangle(47, 50, 6, 200));
        var broken = SignBuilder.Build(inset, SignSamples.Row(300, ("I", waisted)), SignSamples.Prices);
        Assert.Equal(2, broken.Parts.Count);
        // The 6 mm waist has to be over 8 mm wide: 400 mm is the last height that breaks.
        Assert.Contains(broken.Notices, notice => notice.Text.Contains("vỡ thành 2 mảnh")
            && notice.Text.Contains("cao từ 410 mm"));
    }

    [Theory]
    [InlineData(20)]
    [InlineData(12)]
    public void Build_DoesNotTakeTheBottomOfAVForASlit(double degrees)
    {
        // As in the middle of an M: no bit reaches the bottom, however large the letter.
        var half = Math.Tan(degrees * Math.PI / 360) * 250;
        var letter = Region.Rectangle(0, 0, 300, 300)
            .Subtract(Region.From([[new(150, 50), new(150 + half, 300), new(150 - half, 300)]]));
        Assert.Empty(Build("mica-formex", 300, ("M", letter)).Notices);
    }

    [Fact]
    public void Build_GivesTheColorToTheSheetPeopleSee()
    {
        var spec = SignSamples.Spec("alu-khoet");
        var colored = spec with
        {
            FaceColor = "Xanh Lá ",
            Construction = spec.Construction with
            {
                Layers = [spec.Construction.Layers[0], spec.Construction.Layers[1] with { MaterialId = "mica-mau-3" }],
            },
        };
        var parts = SignBuilder.Build(colored, SignSamples.Row(300, ("O", SignSamples.O(300))), SamplePrices.Create())
            .Parts;
        Assert.All(parts, part => Assert.Equal(part.MaterialId == "mica-mau-3" ? "xanh lá" : "", part.Color));
        Assert.Contains(parts, part => part.Color.Length > 0);
    }

    [Fact]
    public void Build_SaysWhichLineIsInTrouble()
    {
        var (large, small) = (SignSamples.I(400), SignSamples.I(60));
        var artwork = new SignArtwork(
        [
            new SignGlyph { Text = "I", Line = 0, Shape = large.Move(0, 200), HeightMm = 400 },
            new SignGlyph { Text = "I", Line = 1, Shape = small, HeightMm = 60 },
        ]);
        var build = SignBuilder.Build(SignSamples.Spec("mica-sang-nhom"), artwork, SignSamples.Prices);
        var notice = Assert.Single(build.Notices, notice => notice.Level == NoticeLevel.Problem);
        Assert.StartsWith("Dòng 2: chữ I", notice.Text);
        Assert.Equal([1], notice.Glyphs);
    }

    [Theory]
    [InlineData("mica-sang-formex")]
    [InlineData("inox-hat-chan")]
    [InlineData("alu-khoet")]
    public void Build_JointsPartsNoSheetHolds(string kind)
    {
        var prices = SamplePrices.Create();
        var artwork = SignSamples.Row(1500, ("E", SignSamples.E(1500)), ("O", SignSamples.O(1500)));
        var build = SignBuilder.Build(SignSamples.Spec(kind), artwork, prices);
        foreach (var part in build.Parts)
        {
            var sizes = prices.Material(part.MaterialId)!.Sizes;
            Assert.Contains(sizes, size => (part.Shape.Width <= size.LengthMm && part.Shape.Height <= size.WidthMm)
                || (part.MayTurn && part.Shape.Height <= size.LengthMm && part.Shape.Width <= size.WidthMm));
        }
        Assert.Contains(build.Notices, notice => notice.Text.Contains("phải chắp mảnh"));
        if (kind != "mica-sang-formex")
            return;
        var faces = build.Parts.Where(part => part.Name.StartsWith("Mặt")).ToList();
        Assert.Equal(artwork.Outline.Area, faces.Sum(part => part.Shape.Area), 0);
        Assert.Contains(faces, part => part.Name.StartsWith("Mặt chữ O, phần 1/2"));
        var crosses = build.Parts.Where(part => part.Name.StartsWith("Đáy")).SelectMany(part => part.Marks)
            .Where(mark => mark.Points.Count == 2).Sum(mark => Region.PathLength([.. mark.Points]) / 2);
        Assert.InRange(crosses, 20 * build.Leds!.Positions.Count, 22 * build.Leds.Positions.Count + 400);
    }

    [Fact]
    public void Build_WarnsAboutSlitsABitCannotEnter()
    {
        var slit = Region.Rectangle(0, 0, 200, 300).Subtract(Region.Rectangle(99, 50, 2, 250));
        var notice = Assert.Single(Build("mica-formex", 300, ("U", slit)).Notices);
        Assert.Contains("khe chỉ rộng 2 mm", notice.Text);
        Assert.Contains("cao từ 450 mm", notice.Text);
        Assert.Empty(Build("mica-formex", 300, ("E", SignSamples.E(300))).Notices);
    }

    [Fact]
    public void Build_TellsASmallThinLetterTheHeightThatLightsIt()
    {
        var notice = Assert.Single(Build("mica-sang-nhom", 80, ("I", Region.Rectangle(0, 0, 3, 80))).Notices,
            notice => notice.Text.Contains("LED"));
        var advised = double.Parse(Regex.Match(notice.Text, "cao từ ([0-9]+) mm").Groups[1].Value);
        Assert.InRange(advised, 400, 1500);
        var taller = Region.Rectangle(0, 0, 3, 80).Scale(advised / 80);
        Assert.DoesNotContain(Build("mica-sang-nhom", advised, ("I", taller)).Notices,
            notice => notice.Text.Contains("cao từ"));
    }

    // Strokes of 3 mm at 300 mm stay too thin for a module at any height advised. Those of 12 mm do not.
    [Fact]
    public void Build_TellsTheHeightOfOneLetterThoughAnotherHasNone()
    {
        var notices = Build("mica-sang-nhom", 300, ("I", Region.Rectangle(0, 0, 12, 300)),
            ("l", Region.Rectangle(0, 0, 3, 300))).Notices.Where(notice => notice.Text.Contains("LED")).ToList();
        Assert.Contains("cao từ", Assert.Single(notices, notice => notice.Text.StartsWith("Chữ I ")).Text);
        Assert.DoesNotContain("cao từ", Assert.Single(notices, notice => notice.Text.StartsWith("Chữ l ")).Text);
    }

    [Fact]
    public void Build_TellsAHeightThatSuitsTheWholeLineThoughItIsFarFromWhatOneLetterNeeds()
    {
        (string, Region)[] Letters(double scale) => [("I", Region.Rectangle(0, 0, 15.1 * scale, 300 * scale)),
            ("l", Region.Rectangle(0, 0, 6 * scale, 300 * scale))];
        var notice = Assert.Single(Build("mica-sang-nhom", 300, Letters(1)).Notices,
            notice => notice.Text.StartsWith("Chữ I ") && notice.Text.Contains("LED"));
        var advised = double.Parse(Regex.Match(notice.Text, "cao từ ([0-9]+) mm").Groups[1].Value);
        Assert.DoesNotContain(Build("mica-sang-nhom", advised, Letters(advised / 300)).Notices,
            notice => notice.Text.Contains("cao từ"));
    }

    [Theory]
    [InlineData(300)]
    [InlineData(900)]
    public void Build_AdvisesNoHeightForASharpVThatIsTightAtAny(double height)
    {
        // 12 mm wide at the top of a letter of 300 mm and 150 mm deep: 4.6 degrees.
        var notch = Region.From([[new PointD(94, 300), new PointD(100, 150), new PointD(106, 300)]], FillRule.EvenOdd);
        var letter = Region.Rectangle(0, 0, 200, 300).Subtract(notch).Scale(height / 300);
        var notice = Assert.Single(Build("mica-formex", height, ("V", letter)).Notices,
            notice => notice.Text.Contains("khe chỉ rộng"));
        Assert.EndsWith("dao 3 mm không lọt. Cắt bằng laser.", notice.Text);
    }

    [Fact]
    public void Build_KeepsCountersOfACutOutPanel()
    {
        var build = Build("alu-khoet", 300, ("A", SignSamples.A(300)), ("O", SignSamples.O(300)),
            ("I", SignSamples.I(300)), ("O", SignSamples.O(300)));
        var panel = build.Parts.Single(part => part.Name == "Tấm nền");
        var counters = build.Parts.Where(part => part.Name.StartsWith("Lòng")).ToList();
        Assert.Equal(new[] { "Lòng chữ A", "Lòng chữ O" }, counters.Select(part => part.Name).Order());
        Assert.Equal(3, counters.Sum(part => part.Quantity));
        Assert.Equal(panel.Shape.Width * panel.Shape.Height, panel.Shape.Area + build.Artwork.Outline.Area
            + counters.Sum(part => part.Quantity * part.Shape.Area), 0);
        var acrylic = build.Parts.Where(part => part.MaterialId == "mica-sua-3").ToList();
        Assert.Equal(3, acrylic.Sum(part => part.Marks.Count));
        Assert.Contains(acrylic, part => part.Name == "Mica độn chữ O, I");
        Assert.All(acrylic, part => Assert.InRange(part.Shape.Height, 324, 324.1));
        Assert.Contains(build.Notices, notice => notice.Text.StartsWith("Có 3 lòng chữ rơi"));
        Assert.NotEmpty(build.Leds!.Positions);
        Assert.Empty(build.Returns);
    }

    [Fact]
    public void Build_KeepsAcrylicOfDistantLettersApart()
    {
        var near = SignSamples.Row(300, ("I", SignSamples.I(300)), ("O", SignSamples.O(300)));
        var moved = near.Glyphs[1] with { Shape = near.Glyphs[1].Shape.Move(200, 0) };
        var apart = new SignArtwork([near.Glyphs[0], moved]);
        var build = SignBuilder.Build(SignSamples.Spec("alu-khoet"), apart, SignSamples.Prices);
        var acrylic = build.Parts.Where(part => part.MaterialId == "mica-sua-3").ToList();
        Assert.Equal(new[] { "Mica độn chữ I", "Mica độn chữ O" }, acrylic.Select(part => part.Name));
        Assert.Equal(new[] { 84.0, 324.0 }, acrylic.Select(part => Math.Round(part.Shape.Width, 1)));
    }

    [Fact]
    public void Build_DividesAPanelLongerThanASheetBetweenLetters()
    {
        var letters = Enumerable.Repeat(("E", SignSamples.E(500)), 9).ToArray();
        var build = Build("alu-khoet", 500, letters);
        var panels = build.Parts.Where(part => part.Name.StartsWith("Tấm nền")).ToList();
        Assert.Equal(2, panels.Count);
        Assert.All(panels, panel => Assert.InRange(panel.Shape.Width, 500, 2440));
        Assert.Equal(panels.Sum(panel => panel.Shape.Width) * panels[0].Shape.Height,
            panels.Sum(panel => panel.Shape.Area) + build.Artwork.Outline.Area, 0);
        Assert.All(build.Parts.Where(part => part.MaterialId == "mica-sua-3"),
            part => Assert.InRange(part.Shape.Width, 100, 2440));
    }

    [Fact]
    public void Build_AddsABackgroundPanelAndChecksItsSize()
    {
        var spec = SignSamples.Spec("mica-formex") with { Panel = new PanelSpec(1000, 500, "alu-3") };
        var artwork = SignSamples.Row(300, ("E", SignSamples.E(300)), ("O", SignSamples.O(300)));
        var build = SignBuilder.Build(spec, artwork, SignSamples.Prices);
        Assert.Equal(500_000, build.Parts.Single(part => part.Name == "Tấm nền").Shape.Area, 0);
        Assert.Empty(build.Notices);
        var small = SignBuilder.Build(spec with { Panel = new PanelSpec(400, 500, "alu-3") }, artwork,
            SignSamples.Prices);
        Assert.Contains(small.Notices, notice => notice.Level == NoticeLevel.Problem
            && notice.Text.Contains("không nằm lọt"));
    }

    [Fact]
    public void Build_WithoutLettersSaysWhatToDo()
    {
        var build = SignBuilder.Build(SignSamples.Spec("mica-formex"), new SignArtwork([]), SignSamples.Prices);
        Assert.False(build.CanBuild);
        Assert.Empty(build.Parts);
    }

    private static SignBuild Build(string constructionId, double height, params (string, Region)[] letters) =>
        SignBuilder.Build(SignSamples.Spec(constructionId), SignSamples.Row(height, letters), SignSamples.Prices);

    private static CutPart PartOf(SignBuild build, string code) => build.Parts.Single(part => part.Id.EndsWith(code));

    private static string CodeOf(LayerRole role) => role switch
    {
        LayerRole.Face => "-M",
        LayerRole.Rim => "-V",
        LayerRole.Back => "-D",
        _ => "-L",
    };

    // Puts the part back where it came from in the letter and measures it against the outline.
    private static void CheckInset(Region letter, Region part, double inset)
    {
        var (dx, dy) = ((letter.MinX + letter.MaxX - part.Width) / 2, (letter.MinY + letter.MaxY - part.Height) / 2);
        foreach (var at in Ruler.AlongEdges(part, 7))
            Assert.Equal(inset, Ruler.ToEdge(letter, at.x + dx, at.y + dy).Distance, 0.02);
    }

    // One ring round the outside and one round every counter; the widest shares the letter's corner.
    private static void CheckRim(Region letter, List<CutPart> rings, double width)
    {
        Assert.Equal(letter.Paths.Count, rings.Count);
        Assert.Equal(letter.Area - letter.Offset(-width).Area, rings.Sum(ring => ring.Shape.Area), 0);
        foreach (var at in Ruler.AlongEdges(rings.MaxBy(ring => ring.Shape.Width)!.Shape, 7))
        {
            var distance = Ruler.ToEdge(letter, at.x + letter.MinX, at.y + letter.MinY).Distance;
            Assert.True(distance < 0.02 || Math.Abs(distance - width) < 0.02, $"rim edge {distance:0.000} mm in");
        }
    }
}
