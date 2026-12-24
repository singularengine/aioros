using Aioros.Markup;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Controls;

/// <summary>
/// Where a layout shows the page inside it. A layout that sets <see cref="PageTransition"/> asks for its pages to move
/// in and out as a <see cref="TransitioningContentControl"/>'s content does: on the desktop the outlet plays the
/// transition from a picture of the page it leaves to the new one, as the View Transitions API animates a picture of the
/// old state, reversed by <see cref="IsTransitionReversed"/>, which the navigator sets going back; on the web the
/// navigation plays it through the View Transitions API. An outlet that sets none keeps <see cref="ContentControl"/>'s
/// template.
/// </summary>
public sealed class Outlet : ContentControl
{
    /// <summary>Defines <see cref="PageTransition"/>.</summary>
    public static readonly StyledProperty<IPageTransition?> PageTransitionProperty =
        AvaloniaProperty.Register<Outlet, IPageTransition?>(nameof(PageTransition));

    /// <summary>Defines <see cref="IsTransitionReversed"/>.</summary>
    public static readonly StyledProperty<bool> IsTransitionReversedProperty =
        AvaloniaProperty.Register<Outlet, bool>(nameof(IsTransitionReversed));

    private const string LeavingPart = "PART_Leaving";

    private static readonly FuncControlTemplate<Outlet> Transitioning = new(static (_, scope) => new Panel
    {
        ClipToBounds = true,
        Children =
        {
            new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentProperty),
                [!ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentTemplateProperty),
                [!ContentPresenter.PaddingProperty] = new TemplateBinding(PaddingProperty),
                [!ContentPresenter.BackgroundProperty] = new TemplateBinding(BackgroundProperty),
                [!ContentPresenter.HorizontalContentAlignmentProperty] = new TemplateBinding(HorizontalContentAlignmentProperty),
                [!ContentPresenter.VerticalContentAlignmentProperty] = new TemplateBinding(VerticalContentAlignmentProperty),
            }.RegisterInNameScope(scope),
            new Image
            {
                Name = LeavingPart,
                IsVisible = false,
                IsHitTestVisible = false,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            }.RegisterInNameScope(scope),
        },
    });

    private Image? _leaving;

    private bool _entering;

    private CancellationTokenSource? _playing;

    /// <summary>The transition the pages play as the outlet's page changes; none, the default, shows the new page at once.</summary>
    public IPageTransition? PageTransition
    {
        get => GetValue(PageTransitionProperty);
        set => SetValue(PageTransitionProperty, value);
    }

    /// <summary>Whether the transition plays backwards, as it does when the navigator goes back.</summary>
    public bool IsTransitionReversed
    {
        get => GetValue(IsTransitionReversedProperty);
        set => SetValue(IsTransitionReversedProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(ContentControl);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _leaving = e.NameScope.Find<Image>(LeavingPart);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ContentProperty && change.OldValue is Control && Plays)
        {
            Picture();
        }

        base.OnPropertyChanged(change);
        if (change.Property == PageTransitionProperty)
        {
            if (change.NewValue is null)
            {
                ClearValue(TemplateProperty);
            }
            else
            {
                Template = Transitioning;
            }
        }
        else if (change.Property == ContentProperty && _leaving is { IsVisible: true } && change.NewValue is Control)
        {
            _entering = true;
            InvalidateArrange();
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var arranged = base.ArrangeOverride(finalSize);
        if (_entering && PageTransition is { } transition && _leaving is { } leaving && Presenter is { } presenter)
        {
            _entering = false;
            var playing = new CancellationTokenSource();
            _playing = playing;
            _ = PlayAsync(transition, leaving, presenter, !IsTransitionReversed, playing);
        }

        return arranged;
    }

    private bool Plays => PageTransition is not null && _leaving is not null && Presenter is { Bounds.Width: > 0, Bounds.Height: > 0 } && VisualRoot is not null && !Web.GetIsWritten(this);

    private void Picture()
    {
        _playing?.Cancel();
        _playing = null;
        var presenter = Presenter!;
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var size = presenter.Bounds.Size;
        var picture = new RenderTargetBitmap(new PixelSize(Math.Max(1, (int)Math.Ceiling(size.Width * scale)), Math.Max(1, (int)Math.Ceiling(size.Height * scale))), new Vector(96 * scale, 96 * scale));
        picture.Render(presenter);
        (_leaving!.Source as IDisposable)?.Dispose();
        _leaving.Source = picture;
        (_leaving.Width, _leaving.Height) = (size.Width, size.Height);
        _leaving.Opacity = 1;
        _leaving.RenderTransform = null;
        _leaving.IsVisible = true;
    }

    private async Task PlayAsync(IPageTransition transition, Image leaving, ContentPresenter presenter, bool forward, CancellationTokenSource playing)
    {
        try
        {
            await transition.Start(leaving, presenter, forward, playing.Token);
        }
        finally
        {
            if (ReferenceEquals(_playing, playing))
            {
                _playing = null;
                leaving.IsVisible = false;
                (leaving.Source as IDisposable)?.Dispose();
                leaving.Source = null;
            }

            playing.Dispose();
        }
    }
}
