using System;
using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using Emu68Imager.App.ViewModels;
using Emu68Imager.App.Views;

namespace Emu68Imager.App.Views.Pages;

public partial class ReviewPage : UserControl
{
    private ReviewViewModel? _review;

    public ReviewPage()
    {
        InitializeComponent();
    }

    // The log keeps its newest line in view.
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_review is not null) _review.Log.CollectionChanged -= OnLogChanged;
        _review = DataContext as ReviewViewModel;
        if (_review is not null)
        {
            _review.Log.CollectionChanged += OnLogChanged;
            _review.Dialogs = new WindowDialogs(this);
        }
    }

    private void OnLogChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        Dispatcher.UIThread.Post(() => LogScroller.ScrollToEnd(), DispatcherPriority.Background);
}
