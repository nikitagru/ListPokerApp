using ListPoker.Core.Model;
using ListPoker.Core.Table;

namespace ListPokerApp.Controls.ScoreTable;

/// <summary>
/// Таблица игры из шести частей в сетке 3×2: углы, шапка, служебные столбцы, тело и итоги.
/// </summary>
/// <remarks>
/// Тело лежит в <see cref="ScrollView"/> в полный размер таблицы и прокручивается штатно — колесом, полосами, касанием.
/// Шапка и итоги сдвигаются вслед за ним по X, служебные столбцы — по Y (<c>TranslationX/Y</c>);
/// каждая из этих частей обрезается своей областью. Углы не двигаются.
/// </remarks>
public sealed partial class ScoreTableView : ContentView
{
    public static readonly BindableProperty StateProperty = BindableProperty.Create(
        nameof(State),
        typeof(TableState),
        typeof(ScoreTableView),
        propertyChanged: (view, _, _) => ((ScoreTableView)view).OnStateChanged());

    /// <summary>Масштаб в процентах, 75–200.</summary>
    public static readonly BindableProperty TableScaleProperty = BindableProperty.Create(
        nameof(TableScale),
        typeof(int),
        typeof(ScoreTableView),
        Settings.DefaultScale,
        coerceValue: (_, value) => Math.Clamp((int)value, Settings.MinScale, Settings.MaxScale),
        propertyChanged: (view, _, _) => ((ScoreTableView)view).OnTableScaleChanged());

    private readonly Grid _grid;
    private readonly ScrollView _scroll;
    private readonly GraphicsView _header;
    private readonly GraphicsView _side;
    private readonly GraphicsView _body;
    private readonly GraphicsView _footer;
    private readonly GraphicsView[] _parts;

    // Точка тела в центре видимой области (в долях размера тела) до смены масштаба.
    // После перестроения разметки она снова ставится в центр.
    private (double X, double Y)? _zoomAnchor;
    private int _scrollRequest;
    private bool _initialScrollDone;
    private int _trackedRow = -1;
    private TableHit? _pointerHit;

    public ScoreTableView()
    {
        var topLeft = CreatePart(TablePart.TopLeft);
        _header = CreatePart(TablePart.Header);
        _side = CreatePart(TablePart.Side);
        _body = CreatePart(TablePart.Body);
        var bottomLeft = CreatePart(TablePart.BottomLeft);
        _footer = CreatePart(TablePart.Footer);
        _parts = [topLeft, _header, _side, _body, bottomLeft, _footer]; // в порядке TablePart

        _scroll = new ScrollView { Orientation = ScrollOrientation.Both, Content = _body };
        _scroll.Scrolled += OnScrolled;
        _scroll.SizeChanged += (_, _) =>
        {
            SetPointerHit(null);
            topLeft.Invalidate();
            if (_initialScrollDone) _ = ScrollAfterLayoutAsync();
            else TryInitialScroll();
        };
        _body.SizeChanged += (_, _) => MoveFrozenParts(_scroll.ScrollX, _scroll.ScrollY);

        _grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(0), new ColumnDefinition(GridLength.Star) },
            RowDefinitions = { new RowDefinition(0), new RowDefinition(GridLength.Star), new RowDefinition(0) },
        };
        _grid.Add(topLeft, 0, 0);
        _grid.Add(ClipArea(_header), 1, 0);
        _grid.Add(ClipArea(_side), 0, 1);
        _grid.Add(_scroll, 1, 1);
        _grid.Add(bottomLeft, 0, 2);
        _grid.Add(ClipArea(_footer), 1, 2);
        Content = _grid;

        // Координаты относительно полноразмерных частей уже учитывают прокрутку.
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, e) => OnCellTapped(e.GetPosition(_body));
        var doubleTap = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
        doubleTap.Tapped += (_, e) =>
        {
            if (HitAt(e.GetPosition(_body)) is { Zone: TableHitZone.Cell } hit) CellDoubleTapped?.Invoke(this, hit);
        };
        var pointer = new PointerGestureRecognizer();
        pointer.PointerMoved += (_, e) => SetPointerHit(HitAt(e.GetPosition(_body)));
        pointer.PointerExited += (_, _) => SetPointerHit(null);
        _body.GestureRecognizers.Add(tap);
        _body.GestureRecognizers.Add(doubleTap);
        _body.GestureRecognizers.Add(pointer);
        var editTap = new TapGestureRecognizer();
        editTap.Tapped += (_, e) => OnEditButtonTapped(e.GetPosition(_side));
        _side.GestureRecognizers.Add(editTap);

        // Платформенные элементы частей существуют только между Loaded и Unloaded.
        Loaded += (_, _) => AttachPlatformInput();
        Unloaded += (_, _) =>
        {
            StopScoreHighlight();
            SetPointerHit(null);
            DetachPlatformInput();
        };
    }

    /// <summary>Прокрутка тела; передаёт событие <see cref="ScrollView.Scrolled"/>.</summary>
    public event EventHandler<ScrolledEventArgs>? Scrolled;

    /// <summary>
    /// Щелчок по ячейке тела. Двойной щелчок даёт и его: под Windows вместе с <see cref="CellDoubleTapped"/>
    /// приходит одиночный (WinUI выдаёт <c>Tapped</c> на первое нажатие; проверено вручную).
    /// Поэтому обработка одиночного щелчка не должна мешать двойному.
    /// </summary>
    public event EventHandler<TableHit>? CellTapped;

    public event EventHandler<TableHit>? CellDoubleTapped;

    public event EventHandler<CellRef>? DarkToggleTapped;
    public event EventHandler<int>? EditApplyTapped;
    public event EventHandler<int>? EditCancelTapped;

    /// <summary>Под указателем другая ячейка тела; <c>null</c> — указатель ушёл с тела.</summary>
    public event EventHandler<TableHit?>? PointerOverCell;

    public TableState? State
    {
        get => (TableState?)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public int TableScale
    {
        get => (int)GetValue(TableScaleProperty);
        set => SetValue(TableScaleProperty, value);
    }

    public double ScrollX => _scroll.ScrollX;

    public double ScrollY => _scroll.ScrollY;

    /// <summary>Геометрия текущего снимка.</summary>
    public TableLayout? CurrentLayout { get; private set; }

    /// <summary>Прокручивает тело так, чтобы строка оказалась в видимой области (с запасом в строку).</summary>
    public Task ScrollToRowAsync(int row, bool animated = false) =>
        ScrollToClampedAsync(_scroll.ScrollX, KeepRowVisible(row, _scroll.ScrollY), animated);

    /// <summary>Прокручивает тело; смещения ограничиваются размером таблицы.</summary>
    public Task ScrollToAsync(double x, double y, bool animated) => ScrollToClampedAsync(x, y, animated);

    /// <summary>
    /// Прямоугольник ячейки в координатах самого контрола — с учётом прокрутки и масштаба.
    /// Для оверлея поверх таблицы (расшифровка «Оч»). <c>null</c>, пока нет таблицы.
    /// </summary>
    public Rect? CellBounds(TableHit hit)
    {
        if (CurrentLayout is not { } layout)
        {
            return null;
        }

        var cell = layout.CellRect(hit.Row, hit.Player, hit.Column);
        return new Rect(
            layout.SideWidth + cell.X - _scroll.ScrollX,
            layout.HeaderHeight + cell.Y - _scroll.ScrollY,
            cell.Width,
            cell.Height);
    }

    /// <summary>Платформенная обработка колеса мыши; под Windows — в <c>Platforms/Windows/ScoreTableView.Windows.cs</c>.</summary>
    partial void AttachPlatformInput();

    partial void DetachPlatformInput();

    private GraphicsView CreatePart(TablePart part) => new()
    {
        Drawable = new TableDrawable(this, part),
        // У каждой части явный размер (см. RebuildLayout); при выравнивании Fill MAUI такой элемент центрирует,
        // а части должны стоять в левом верхнем углу своей области.
        HorizontalOptions = LayoutOptions.Start,
        VerticalOptions = LayoutOptions.Start,
    };

    // AbsoluteLayout меряет детей без ограничений, поэтому часть получает полный размер, а лишнее обрезается.
    private static AbsoluteLayout ClipArea(View part)
    {
        var clip = new AbsoluteLayout { IsClippedToBounds = true };
        clip.Add(part);
        return clip;
    }

    internal float ScoreHighlightOpacity { get; private set; }

    private void StopScoreHighlight()
    {
        this.AbortAnimation(nameof(ScoreHighlightOpacity));
        ScoreHighlightOpacity = 0;
    }

    private void OnStateChanged()
    {
        StopScoreHighlight();
        if (IsLoaded && State?.Rows.Any(row => row.Players.Any(p => p.Score.ScoreChanged)) == true)
        {
            this.Animate(nameof(ScoreHighlightOpacity), opacity =>
            {
                ScoreHighlightOpacity = (float)opacity;
                _body.Invalidate();
            }, start: 1, end: 0, rate: 32, length: 1000);
        }

        SetPointerHit(null);
        var previousRow = _trackedRow;
        _trackedRow = -1;
        if (State is { } state)
        {
            for (var index = 0; index < state.Rows.Length; index++)
            {
                if (state.Rows[index].Kind == TableRowKind.Editing)
                {
                    _trackedRow = index;
                    break;
                }
                if (state.Rows[index].ShowActiveMarker) _trackedRow = index;
            }
        }

        if (State is { } table && CurrentLayout is { } layout && table.Headers.Length == layout.PlayerCount &&
            table.Rows.Length == layout.RowCount && table.EarlyFinishAfterRound == layout.EarlyFinishAfterRound)
        {
            InvalidateParts();
        }
        else
        {
            _initialScrollDone = false;
            RebuildLayout();
        }
        if (!_initialScrollDone)
        {
            TryInitialScroll();
        }
        else if (previousRow != _trackedRow || State?.Focus is not null)
        {
            _ = ScrollAfterLayoutAsync();
        }
    }

    private void OnTableScaleChanged()
    {
        // Если прошлое восстановление ещё не применено (быстрые щелчки), центр остаётся прежним.
        if (CurrentLayout is { } old && _zoomAnchor is null && _scroll.Width > 0 && _scroll.Height > 0)
        {
            _zoomAnchor = (
                (_scroll.ScrollX + Math.Min(_scroll.Width, old.BodyWidth) / 2) / old.BodyWidth,
                (_scroll.ScrollY + Math.Min(_scroll.Height, old.BodyHeight) / 2) / old.BodyHeight);
        }

        RebuildLayout();
        _ = ScrollAfterLayoutAsync();
    }

    private void RebuildLayout()
    {
        SetPointerHit(null);
        if (State is not { } table)
        {
            CurrentLayout = null;
            _zoomAnchor = null;
            foreach (var part in _parts)
            {
                part.WidthRequest = 0;
                part.HeightRequest = 0;
            }
            InvalidateParts();
            return;
        }

        var layout = new TableLayout(table.Headers.Length, table.Rows.Length, TableScale, table.EarlyFinishAfterRound);
        CurrentLayout = layout;

        _grid.ColumnDefinitions[0].Width = layout.SideWidth;
        _grid.RowDefinitions[0].Height = layout.HeaderHeight;
        _grid.RowDefinitions[2].Height = layout.FooterHeight;
        foreach (var part in Enum.GetValues<TablePart>())
        {
            var size = layout.PartSize(part);
            _parts[(int)part].WidthRequest = size.Width;
            _parts[(int)part].HeightRequest = size.Height;
        }

        InvalidateParts();
    }

    private void InvalidateParts()
    {
        foreach (var part in _parts)
        {
            part.Invalidate();
        }
    }

    private void OnScrolled(object? sender, ScrolledEventArgs e)
    {
        SetPointerHit(null);
        MoveFrozenParts(e.ScrollX, e.ScrollY);
        Scrolled?.Invoke(this, e);
    }

    private void MoveFrozenParts(double x, double y)
    {
        _header.TranslationX = -x;
        _footer.TranslationX = -x;
        _side.TranslationY = -y;
    }

    private TableHit? HitAt(Point? position) =>
        position is { } point && CurrentLayout is { } layout && State is { } state
            ? layout.HitTest(new PointF((float)point.X, (float)point.Y), state)
            : null;

    private void OnCellTapped(Point? position)
    {
        if (HitAt(position) is { } hit)
        {
            if (hit.Zone == TableHitZone.DarkMark && hit.InputCell is { } cell)
            {
                DarkToggleTapped?.Invoke(this, cell);
            }
            else
            {
                CellTapped?.Invoke(this, hit);
            }
        }
    }

    private void OnEditButtonTapped(Point? position)
    {
        if (position is { } point && CurrentLayout is { } layout && State is { } state &&
            layout.HitTestEditButton(new PointF((float)point.X, (float)point.Y), state) is { } hit)
        {
            var handler = hit.Button == EditButton.Apply ? EditApplyTapped : EditCancelTapped;
            handler?.Invoke(this, hit.Row);
        }
    }

    private void SetPointerHit(TableHit? hit)
    {
        if (hit != _pointerHit)
        {
            _pointerHit = hit;
            PointerOverCell?.Invoke(this, hit);
        }
    }

    private void TryInitialScroll()
    {
        if (!_initialScrollDone && CurrentLayout is not null && _scroll.Width > 0 && _scroll.Height > 0)
        {
            _initialScrollDone = true;
            _ = ScrollAfterLayoutAsync();
        }
    }

    /// <summary>После прохода разметки: центр после смены масштаба и активная строка в видимой области.</summary>
    private async Task ScrollAfterLayoutAsync()
    {
        var request = ++_scrollRequest;
        await WhenBodyArrangedAsync();
        if (request != _scrollRequest || CurrentLayout is not { } layout)
        {
            return;
        }

        double x = _scroll.ScrollX;
        double y = _scroll.ScrollY;
        if (_zoomAnchor is { } anchor)
        {
            x = anchor.X * layout.BodyWidth - Math.Min(_scroll.Width, layout.BodyWidth) / 2;
            y = anchor.Y * layout.BodyHeight - Math.Min(_scroll.Height, layout.BodyHeight) / 2;
            _zoomAnchor = null;
        }

        if (State?.Focus is { } focus)
        {
            // Если блок шире окна, показываем его начало с именем и обеими ячейками ввода.
            var cell = layout.CellRect(focus);
            var left = layout.BlockX(focus.Player);
            var right = Math.Min(left + layout.BlockWidth, left + _scroll.Width);
            if (cell.Right > right)
            {
                left = cell.Left;
                right = cell.Right;
            }
            if (left < x) x = left;
            else if (right > x + _scroll.Width) x = right - _scroll.Width;
            y = KeepRowVisible(focus.Round, y);
        }
        else
        {
            y = KeepRowVisible(_trackedRow, y);
        }
        await ScrollToClampedAsync(x, y, animated: false);
    }

    // Новый размер тела применяется на ближайшем проходе разметки; прокручивать раньше нельзя —
    // ScrollView ограничит смещение прежним размером.
    private async Task WhenBodyArrangedAsync()
    {
        if (CurrentLayout is not { } layout || IsBodyArranged(layout))
        {
            return;
        }

        var arranged = new TaskCompletionSource();
        void OnSizeChanged(object? sender, EventArgs e)
        {
            if (CurrentLayout is { } current && IsBodyArranged(current))
            {
                arranged.TrySetResult();
            }
        }

        _body.SizeChanged += OnSizeChanged;
        try
        {
            await Task.WhenAny(arranged.Task, Task.Delay(500));
        }
        finally
        {
            _body.SizeChanged -= OnSizeChanged;
        }
    }

    private bool IsBodyArranged(TableLayout layout) =>
        Math.Abs(_body.Width - layout.BodyWidth) < 0.5 && Math.Abs(_body.Height - layout.BodyHeight) < 0.5;

    /// <summary>Смещение по Y, при котором строка видна целиком, по возможности с запасом в строку сверху и снизу.</summary>
    private double KeepRowVisible(int row, double y)
    {
        if (CurrentLayout is not { } layout || row < 0 || row >= layout.RowCount || _scroll.Height <= 0)
        {
            return y;
        }

        var viewport = _scroll.Height;
        var margin = Math.Clamp((viewport - layout.RowHeight) / 2, 0, layout.RowHeight);
        var rect = layout.RowRect(row);
        var top = rect.Top - margin;
        var bottom = rect.Bottom + margin;
        if (top < y)
        {
            return top;
        }

        return bottom > y + viewport ? bottom - viewport : y;
    }

    private Task ScrollToClampedAsync(double x, double y, bool animated)
    {
        if (CurrentLayout is not { } layout || _scroll.Width <= 0 || _scroll.Height <= 0)
        {
            return Task.CompletedTask;
        }

        x = Math.Clamp(x, 0, Math.Max(0, layout.BodyWidth - _scroll.Width));
        y = Math.Clamp(y, 0, Math.Max(0, layout.BodyHeight - _scroll.Height));

        // Если смещение не меняется, ScrollView может так и не завершить задачу — не вызываем его.
        if (Math.Abs(x - _scroll.ScrollX) < 0.5 && Math.Abs(y - _scroll.ScrollY) < 0.5)
        {
            return Task.CompletedTask;
        }

        return _scroll.ScrollToAsync(x, y, animated);
    }
}
