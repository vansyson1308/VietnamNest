#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using OpenNest.Product.Pages.Signs.Model;
using VietnamNest.Shop.Mockups;
using VietnamNest.Shop.Pricing;
using VietnamNest.Shop.Signs;

namespace OpenNest.Product.Pages.Mockups;

/// <summary>
/// One sign on one photo without its window: where the corners and the sign are, how large it is, and what
/// every drag does. Each finished change is a step to undo.
/// </summary>
internal sealed class MockupDesk
{
    /// <summary>A sign this close to its size in the order is meant to be that size.</summary>
    private const double SameSize = 0.015;
    private const double Smallest = 0.05;
    private const double MostOff = 2;
    private const double Largest = 20;

    private readonly Func<SignSpec, SignBuild> draft;
    private readonly PriceBook prices;
    private InputHistory<State> history;
    private State? beforeDrag;

    /// <summary>The mockup belongs to one size of the sign, so both are undone together.</summary>
    private sealed record State(SignMockup Mockup, SignBuild Build);

    /// <param name="draft">Works the sign out again after its size changed.</param>
    public MockupDesk(SignMockup mockup, SignBuild build, PriceBook prices, Func<SignSpec, SignBuild> draft)
    {
        (this.prices, this.draft) = (prices, draft);
        history = new InputHistory<State>(new State(mockup, build));
        Work();
    }

    public event Action? Changed;

    public SignMockup Mockup => history.Current.Mockup;
    public SignBuild Build => history.Current.Build;
    public SignLook Look { get; private set; } = null!;

    /// <summary>The wall, or null while the corners make none.</summary>
    public WallView? View { get; private set; }

    public bool CanUndo => history.CanUndo;
    public bool IsDragging => beforeDrag is not null;
    public bool IsToScale => View is { IsToScale: true };
    public bool IsOrderSize => Mockup.Scale == 1;

    /// <summary>The sign's outer size on the photo, in true millimeters.</summary>
    public (double Width, double Height) Size
    {
        get
        {
            var (width, height) = MockupRenderer.SizeOf(Build);
            return (width * Mockup.Scale, height * Mockup.Scale);
        }
    }

    /// <summary>A new photo with the sign in the middle of a first frame.</summary>
    public static SignMockup Start(string name, OpenedPhoto photo)
    {
        var frame = FrameGuess.For(photo.Image);
        return new SignMockup
        {
            Photo = name,
            PhotoWidth = photo.Image.Width,
            PhotoHeight = photo.Image.Height,
            Focal35Mm = photo.Focal35Mm,
            Frame = frame,
            Ruler = FrameGuess.RulerFor(frame),
        };
    }

    /// <summary>The corners of the sign on the photo, clockwise from the upper left; empty without a wall.</summary>
    public IReadOnlyList<PixelPoint> SignCorners() =>
        View is { } view ? MockupRenderer.OutlineOf(Mockup, Build, view) : [];

    public void Undo()
    {
        history.Undo();
        Refresh();
    }

    /// <param name="field">Names what is being typed or nudged, so that it is one step to undo.</param>
    public void Edit(Func<SignMockup, SignMockup> change, string? field = null)
    {
        var next = change(Mockup);
        if (next == Mockup)
            return;
        history.Push(history.Current with { Mockup = next }, field);
        Refresh();
    }

    /// <summary>From here to <see cref="EndDrag"/> every change is part of one step.</summary>
    public void StartDrag() => beforeDrag = history.Current;

    public void EndDrag()
    {
        if (beforeDrag is not { } before)
            return;
        beforeDrag = null;
        var after = history.Current;
        if (after != before)
        {
            history.Replace(before);
            history.Push(after);
        }
        Changed?.Invoke();
    }

    /// <summary>Moves one corner. A place where the corners would make no wall is not taken.</summary>
    public void MoveCorner(int index, PixelPoint to)
    {
        var frame = Mockup.Frame.WithCorner(index, Inside(to));
        if (frame.IsUsable)
            Drag(Mockup with { Frame = frame, FrameAspect = null });
    }

    public void MoveFrame(WallFrame from, double dx, double dy)
    {
        var frame = from.Move(dx, dy);
        if (frame.Corners().All(corner => Inside(corner) == corner))
            Drag(Mockup with { Frame = frame, FrameAspect = null });
    }

    public void MoveRulerEnd(bool isStart, PixelPoint to)
    {
        var at = Inside(to);
        var ruler = isStart ? Mockup.Ruler with { From = at } : Mockup.Ruler with { To = at };
        if (ruler.From.DistanceTo(ruler.To) > 4)
            Drag(Mockup with { Ruler = ruler, FrameAspect = null });
    }

    public void MoveRuler(KnownLength before, double dx, double dy)
    {
        var moved = before with
        {
            From = new PixelPoint(before.From.X + dx, before.From.Y + dy),
            To = new PixelPoint(before.To.X + dx, before.To.Y + dy),
        };
        if (Inside(moved.From) == moved.From && Inside(moved.To) == moved.To)
            Drag(Mockup with { Ruler = moved, FrameAspect = null });
    }

    /// <summary>The true length of the ruler; null goes back to an assumed size.</summary>
    public void SetLength(double? mm) => Edit(mockup => mockup with
    {
        Ruler = mockup.Ruler with { LengthMm = mm },
        FrameAspect = mm is null ? null : mockup.FrameAspect,
    }, "length");

    /// <summary>
    /// The frame's other true side, for a photo whose lens was guessed wrong. Returns false when it cannot
    /// go with the ruler's length.
    /// </summary>
    public bool SetOtherSide(double? mm)
    {
        if (mm is not { } length)
        {
            Edit(mockup => mockup with { FrameAspect = null }, "side");
            return true;
        }
        if (View?.AspectWith(Mockup.Ruler, length) is not { } aspect || !IsLikely(aspect))
            return false;
        Edit(mockup => mockup with { FrameAspect = aspect }, "side");
        return true;
    }

    /// <summary>A lens guessed wrong is off by a third at most; more than that is a slip of the finger.</summary>
    private bool IsLikely(double aspect) =>
        MockupRenderer.ViewOf(Mockup with { FrameAspect = null }, Build) is { } guess
        && aspect / (guess.WidthMm / guess.HeightMm) is > 1 / MostOff and < MostOff;

    /// <summary>Slides the sign along the wall by a distance in millimeters from where it was.</summary>
    public void MoveSign(SignMockup from, double dx, double dy)
    {
        if (View is not { } view)
            return;
        Drag(Mockup with
        {
            CenterX = System.Math.Clamp(from.CenterX + dx / view.WidthMm, -5, 6),
            CenterY = System.Math.Clamp(from.CenterY + dy / view.HeightMm, -5, 6),
        });
    }

    public void ResizeSign(double scale)
    {
        if (!double.IsFinite(scale))
            return;
        var kept = System.Math.Abs(scale - 1) < SameSize ? 1 : System.Math.Clamp(scale, Smallest, Largest);
        Drag(Mockup with { Scale = kept });
    }

    public void CenterSign() => Edit(mockup => mockup with { CenterX = 0.5, CenterY = 0.5 });

    public void BackToOrderSize() => Edit(mockup => mockup with { Scale = 1 });

    /// <summary>Makes the sign of the order as large as it is on the photo.</summary>
    public void TakeSizeIntoOrder()
    {
        if (IsOrderSize)
            return;
        var build = draft(SignResize.By(Build.Spec, Mockup.Scale));
        if (build.Artwork.Glyphs.Count == 0)
            return;
        history.Push(new State(Mockup with { Scale = 1 }, build));
        Refresh();
    }

    public void AddCover(CoverStroke stroke) =>
        Edit(mockup => mockup with { Covers = [.. mockup.Covers, stroke] });

    public void RemoveLastCover() =>
        Edit(mockup => mockup.Covers.Count == 0 ? mockup : mockup with { Covers = mockup.Covers.SkipLast(1).ToList() });

    public void RemoveCovers() =>
        Edit(mockup => mockup.Covers.Count == 0 ? mockup : mockup with { Covers = [] });

    private void Drag(SignMockup next)
    {
        if (next == Mockup)
            return;
        if (IsDragging)
            history.Replace(history.Current with { Mockup = next });
        else
            history.Push(history.Current with { Mockup = next }, "nudge");
        Refresh();
    }

    private PixelPoint Inside(PixelPoint at) => new(Round(at.X, Mockup.PhotoWidth), Round(at.Y, Mockup.PhotoHeight));

    private static double Round(double value, int most) => System.Math.Round(System.Math.Clamp(value, 0, most), 1);

    private void Refresh()
    {
        Work();
        Changed?.Invoke();
    }

    private void Work()
    {
        View = MockupRenderer.ViewOf(Mockup, Build);
        Look = LookOf(Build, prices);
    }

    /// <summary>The colors the sign has on the sign page.</summary>
    public static SignLook LookOf(SignBuild build, PriceBook prices)
    {
        var construction = build.Spec.Construction;
        var face = construction.Layers.FirstOrDefault(layer => layer.Role is LayerRole.Face or LayerRole.Diffuser);
        var panel = construction.Layers.FirstOrDefault(layer => layer.Role == LayerRole.Panel)?.MaterialId
            ?? build.Spec.Panel?.MaterialId;
        return SignLook.Of(build, prices, ToRgb(SignColors.Of(prices.Material(face?.MaterialId ?? ""),
            build.Spec.FaceColor)), ToRgb(SignColors.Of(prices.Material(panel ?? ""))));
    }

    private static Rgb ToRgb(Color color) => new(color.R, color.G, color.B);
}
