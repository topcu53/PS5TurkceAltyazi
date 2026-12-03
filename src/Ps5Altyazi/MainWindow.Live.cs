using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Ps5Altyazi.Logging;

namespace Ps5Altyazi;

/// <summary>
/// "Canlı çeviri" sekmesi: TV'si eski olan (TV uygulaması kurulamayan) ya da TV'ye bakmak istemeyen kullanıcı
/// çeviriyi doğrudan bilgisayardan okur. Büyük Türkçe yazı, altında isteğe bağlı İngilizce, aşağıda önceki satırlar.
/// Yazı boyu ayarlanır, tam ekran (F11) ve "hep üstte" seçenekleri var.
/// </summary>
public partial class MainWindow
{
    private const int LiveHistoryMax = 8;
    private bool _liveBuilt, _liveFullscreen;
    private WindowState _liveOldState;
    private TextBlock _liveTr = null!, _liveEn = null!, _liveHint = null!, _liveSizeText = null!;
    private StackPanel _livePast = null!;
    private Border _liveCard = null!, _liveTopBar = null!;
    private Button _liveStart = null!, _liveFullBtn = null!;
    private string _liveCurTr = "", _liveCurEn = "", _liveLastEn = "";
    private bool _liveCurDone;

    private void BuildLivePage()
    {
        if (_liveBuilt || LivePage == null) return;
        _liveBuilt = true;
        var dim = (Brush)FindResource("TextDim");

        var root = new DockPanel { LastChildFill = true };

        // ── Üst çubuk: başlık · yazı boyu · İngilizce · hep üstte · tam ekran
        var bar = new Grid();
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Canlı çeviri", FontSize = 24, FontWeight = FontWeights.Bold });
        titles.Children.Add(new TextBlock
        {
            Text = "TV'n eskiyse ya da TV uygulaması yoksa çeviriyi buradan oku. Oyun TV'de, Türkçesi bu ekranda.",
            Foreground = dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 12, 0),
        });
        bar.Children.Add(titles);

        var tools = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        Button Tool(string text, string tip, RoutedEventHandler click)
        {
            var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(6, 3, 0, 3), MinWidth = 40 };
            b.Click += click;
            tools.Children.Add(b);
            return b;
        }
        Tool("A−", "Yazıyı küçült", (_, _) => LiveSize(-4));
        _liveSizeText = new TextBlock { Foreground = dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 2, 0), MinWidth = 44, TextAlignment = TextAlignment.Center };
        tools.Children.Add(_liveSizeText);
        Tool("A+", "Yazıyı büyüt", (_, _) => LiveSize(+4));
        var en = new CheckBox { Content = "İngilizce", IsChecked = _settings.LiveShowEnglish, Margin = new Thickness(14, 3, 0, 3), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Türkçenin altında oyundaki İngilizceyi de göster" };
        en.Click += (_, _) => { _settings.LiveShowEnglish = en.IsChecked == true; SaveSettings(); LiveRender(); };
        tools.Children.Add(en);
        var top = new CheckBox { Content = "Hep üstte", IsChecked = false, Margin = new Thickness(14, 3, 0, 3), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Program penceresi diğer pencerelerin üstünde kalsın" };
        top.Click += (_, _) => Topmost = top.IsChecked == true;
        tools.Children.Add(top);
        _liveFullBtn = Tool("⛶  Tam ekran (F11)", "Yalnız çeviri görünsün; çıkmak için F11 ya da Esc", (_, _) => ToggleLiveFullscreen());
        Grid.SetColumn(tools, 1);
        bar.Children.Add(tools);
        _liveTopBar = new Border { Child = bar, Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(_liveTopBar, Dock.Top);
        root.Children.Add(_liveTopBar);

        // ── Önceki satırlar (altta)
        var pastBox = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        pastBox.Children.Add(new TextBlock { Text = "Önceki satırlar", Foreground = dim, FontSize = 13, Margin = new Thickness(4, 0, 0, 6) });
        _livePast = new StackPanel();
        pastBox.Children.Add(_livePast);
        var pastScroll = new ScrollViewer { Content = pastBox, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 320 };
        DockPanel.SetDock(pastScroll, Dock.Bottom);
        root.Children.Add(pastScroll);

        // ── Şu anki satır: büyük kart, ortada
        var cur = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 18, 24, 18) };
        _liveTr = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontWeight = FontWeights.SemiBold, LineHeight = double.NaN };
        _liveEn = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = dim, Margin = new Thickness(0, 14, 0, 0) };
        _liveHint = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = dim, FontSize = 16 };
        _liveStart = new Button { Content = "▶   Çeviriyi başlat", Padding = new Thickness(22, 10, 22, 10), Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        if (TryFindResource("Primary") is Style primary) _liveStart.Style = primary;
        _liveStart.Click += (s, e) => StartStop_Click(s, e);
        cur.Children.Add(_liveHint);
        cur.Children.Add(_liveStart);
        cur.Children.Add(_liveTr);
        cur.Children.Add(_liveEn);
        _liveCard = new Border { Child = cur, MinHeight = 220 };
        if (TryFindResource("Panel") is Style panel) _liveCard.Style = panel;
        root.Children.Add(_liveCard);

        LivePage.Children.Add(root);
        LiveRender();
    }

    /// <summary>SetText'ten: canlı Türkçe / İngilizce değişti.</summary>
    private void LiveOnText(TextBlock tb, string text, Brush color)
    {
        if (!_liveBuilt) return;
        // Gerçek satır: normal renkte yazılan metin ("—" / "…" yer tutucu; gecikme / hata yazıları turuncu / kırmızı)
        bool real = ReferenceEquals(color, Neutral) && text != "—" && text != "…" && text != "(okunamadı)";
        if (ReferenceEquals(tb, EnglishText))
        {
            if (real) _liveLastEn = text;
            return;
        }
        // Türkçe
        if (real)
        {
            if (text == _liveCurTr) { _liveCurDone = false; LiveRender(); return; }
            // Aynı İngilizcenin daha iyi çevirisi gelmişse (çeşitleme) yerini al; yoksa eskisi geçmişe iner
            if (_liveCurTr.Length > 0 && _liveCurEn != _liveLastEn) LivePush(_liveCurTr, _liveCurEn);
            _liveCurTr = text;
            _liveCurEn = _liveLastEn;
            _liveCurDone = false;
        }
        else if (text == "—" && _liveCurTr.Length > 0)
        {
            _liveCurDone = true; // altyazı bitti: satır soluklaşır ama okumaya devam edilebilsin diye kalır
        }
        LiveRender();
    }

    private void LivePush(string tr, string en)
    {
        var item = new StackPanel { Margin = new Thickness(4, 0, 4, 10) };
        item.Children.Add(new TextBlock { Text = tr, TextWrapping = TextWrapping.Wrap, FontSize = Math.Max(15, _settings.LiveFontSize * 0.45) });
        if (_settings.LiveShowEnglish && en.Length > 0)
            item.Children.Add(new TextBlock { Text = en, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Foreground = (Brush)FindResource("TextDim"), Margin = new Thickness(0, 2, 0, 0) });
        _livePast.Children.Insert(0, item);
        while (_livePast.Children.Count > LiveHistoryMax) _livePast.Children.RemoveAt(_livePast.Children.Count - 1);
        for (int i = 0; i < _livePast.Children.Count; i++) _livePast.Children[i].Opacity = Math.Max(0.35, 0.9 - i * 0.08);
    }

    private void LiveRender()
    {
        if (!_liveBuilt) return;
        double fs = Math.Clamp(_settings.LiveFontSize, 24, 96);
        _liveSizeText.Text = $"{fs:F0} pt";
        _liveTr.FontSize = fs;
        _liveEn.FontSize = Math.Max(14, fs * 0.42);
        bool running = _capture != null;
        bool has = _liveCurTr.Length > 0;
        _liveTr.Text = _liveCurTr;
        _liveTr.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        _liveTr.Opacity = _liveCurDone ? 0.45 : 1;
        _liveEn.Text = _liveCurEn;
        _liveEn.Visibility = has && _settings.LiveShowEnglish && _liveCurEn.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _liveEn.Opacity = _liveCurDone ? 0.45 : 1;
        _liveStart.Visibility = !running && !has ? Visibility.Visible : Visibility.Collapsed;
        _liveHint.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
        _liveHint.Text = running
            ? "Altyazı bekleniyor… Oyunda biri konuştuğunda Türkçesi burada büyük harflerle çıkar."
            : "Çeviri kapalı. Başlatınca oyundaki altyazının Türkçesi burada görünür.";
    }

    private void LiveSize(int delta)
    {
        _settings.LiveFontSize = Math.Clamp(_settings.LiveFontSize + delta, 24, 96);
        SaveSettings();
        LiveRender();
    }

    /// <summary>F11: yalnız çeviri görünsün (üst bant ve araç çubuğu gizlenir, pencere ekranı kaplar).</summary>
    private void ToggleLiveFullscreen()
    {
        if (!_liveBuilt) return;
        _liveFullscreen = !_liveFullscreen;
        if (_liveFullscreen)
        {
            if (NavLive.IsChecked != true) NavLive.IsChecked = true;
            _liveOldState = WindowState;
            HeaderBar.Visibility = Visibility.Collapsed;
            CaptionButtons.Visibility = Visibility.Collapsed;
            _liveTopBar.Visibility = Visibility.Collapsed;
            WindowState = WindowState.Maximized;
            Log.Info("Canlı çeviri tam ekran (çıkmak için F11 ya da Esc).");
        }
        else
        {
            HeaderBar.Visibility = Visibility.Visible;
            CaptionButtons.Visibility = Visibility.Visible;
            _liveTopBar.Visibility = Visibility.Visible;
            WindowState = _liveOldState;
        }
    }

    /// <summary>Window_KeyDown'dan: F11 tam ekran, tam ekrandayken Esc çıkar. true: işlendi.</summary>
    private bool HandleLiveKey(KeyEventArgs e)
    {
        if (e.Key == Key.F11 && (NavLive.IsChecked == true || _liveFullscreen)) { ToggleLiveFullscreen(); e.Handled = true; return true; }
        if (e.Key == Key.Escape && _liveFullscreen) { ToggleLiveFullscreen(); e.Handled = true; return true; }
        return false;
    }
}
