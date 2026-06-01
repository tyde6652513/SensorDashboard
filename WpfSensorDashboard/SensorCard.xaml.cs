using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WpfSensorDashboard
{
    public partial class SensorCard : UserControl
    {
        public SensorCard()
        {
            InitializeComponent();
            UpdateBulbBrightness();
        }

        // ── SensorName ───────────────────────────────────────────────────
        public static readonly DependencyProperty SensorNameProperty =
            DependencyProperty.Register("SensorName", typeof(string), typeof(SensorCard),
                new PropertyMetadata("SENSOR"));

        public string SensorName
        {
            get { return (string)GetValue(SensorNameProperty); }
            set { SetValue(SensorNameProperty, value); }
        }

        // ── ThemeColor ───────────────────────────────────────────────────
        public static readonly DependencyProperty ThemeColorProperty =
            DependencyProperty.Register("ThemeColor", typeof(Brush), typeof(SensorCard),
                new PropertyMetadata(Brushes.White, OnThemeColorChanged));

        public Brush ThemeColor
        {
            get { return (Brush)GetValue(ThemeColorProperty); }
            set { SetValue(ThemeColorProperty, value); }
        }

        // ── PercentValue ─────────────────────────────────────────────────
        public static readonly DependencyProperty PercentValueProperty =
            DependencyProperty.Register("PercentValue", typeof(string), typeof(SensorCard),
                new PropertyMetadata("0", OnPercentValueChanged));

        public string PercentValue
        {
            get { return (string)GetValue(PercentValueProperty); }
            set { SetValue(PercentValueProperty, value); }
        }

        // ── LightLevel ───────────────────────────────────────────────────
        public static readonly DependencyProperty LightLevelProperty =
            DependencyProperty.Register("LightLevel", typeof(string), typeof(SensorCard),
                new PropertyMetadata("0", OnLightLevelChanged));

        public string LightLevel
        {
            get { return (string)GetValue(LightLevelProperty); }
            set { SetValue(LightLevelProperty, value); }
        }

        // ── LightLevelMin ────────────────────────────────────────────────
        public static readonly DependencyProperty LightLevelMinProperty =
            DependencyProperty.Register("LightLevelMin", typeof(int), typeof(SensorCard),
                new PropertyMetadata(1, OnRangeChanged));

        public int LightLevelMin
        {
            get { return (int)GetValue(LightLevelMinProperty); }
            set { SetValue(LightLevelMinProperty, value); }
        }

        // ── LightLevelMax ────────────────────────────────────────────────
        public static readonly DependencyProperty LightLevelMaxProperty =
            DependencyProperty.Register("LightLevelMax", typeof(int), typeof(SensorCard),
                new PropertyMetadata(3, OnRangeChanged));

        public int LightLevelMax
        {
            get { return (int)GetValue(LightLevelMaxProperty); }
            set { SetValue(LightLevelMaxProperty, value); }
        }

        // ── RawData ──────────────────────────────────────────────────────
        public static readonly DependencyProperty RawDataProperty =
            DependencyProperty.Register("RawData", typeof(string), typeof(SensorCard),
                new PropertyMetadata("0", OnRawDataChanged));

        public string RawData
        {
            get { return (string)GetValue(RawDataProperty); }
            set { SetValue(RawDataProperty, value); }
        }

        // ── RawDataMax ───────────────────────────────────────────────────
        public static readonly DependencyProperty RawDataMaxProperty =
            DependencyProperty.Register("RawDataMax", typeof(int), typeof(SensorCard),
                new PropertyMetadata(13000, OnRangeChanged));

        public int RawDataMax
        {
            get { return (int)GetValue(RawDataMaxProperty); }
            set { SetValue(RawDataMaxProperty, value); }
        }

        // ── RawDataMin ───────────────────────────────────────────────────
        public static readonly DependencyProperty RawDataMinProperty =
            DependencyProperty.Register("RawDataMin", typeof(int), typeof(SensorCard),
                new PropertyMetadata(0, OnRangeChanged));

        public int RawDataMin
        {
            get { return (int)GetValue(RawDataMinProperty); }
            set { SetValue(RawDataMinProperty, value); }
        }

        // ── MinBrightness ─────────────────────────────────────────────────
        // 0.0 = rawdata min 對應亮度 0%（全暗）
        // 0.05 = rawdata min 對應亮度 5%，max 仍為 100%
        public static readonly DependencyProperty MinBrightnessProperty =
            DependencyProperty.Register("MinBrightness", typeof(double), typeof(SensorCard),
                new PropertyMetadata(0.10, OnMinBrightnessChanged));

        public double MinBrightness
        {
            get { return (double)GetValue(MinBrightnessProperty); }
            set { SetValue(MinBrightnessProperty, value); }
        }

        private static void OnMinBrightnessChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SensorCard)d).UpdateBulbBrightness();
        }

        // ── DP Callbacks ─────────────────────────────────────────────────
        private static void OnPercentValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SensorCard)d).UpdateBulbBrightness();
        }

        private static void OnThemeColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SensorCard)d).UpdateBulbBrightness();
        }

        private static void OnLightLevelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SensorCard)d).UpdatePercentFromRawData();
        }

        private static void OnRawDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SensorCard)d).UpdatePercentFromRawData();
        }

        private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SensorCard)d).UpdatePercentFromRawData();
        }

        // ── RawData + LightLevel → PercentValue ──────────────────────────
        private void UpdatePercentFromRawData()
        {
            // 解析 RawData
            double rawValue;
            if (!double.TryParse(RawData, NumberStyles.Float, CultureInfo.InvariantCulture, out rawValue) &&
                !double.TryParse(RawData, NumberStyles.Float, CultureInfo.CurrentCulture, out rawValue))
                rawValue = 0.0;

            // 解析 LightLevel，並 clamp 到有效範圍
            int currentLight;
            if (!int.TryParse(LightLevel, out currentLight))
                currentLight = LightLevelMin;
            currentLight = Math.Max(LightLevelMin, Math.Min(LightLevelMax, currentLight));

            int totalLevels = LightLevelMax - LightLevelMin + 1;
            if (totalLevels < 1) totalLevels = 1;

            int levelIndex = currentLight - LightLevelMin;  // 0-based

            // 在當前檔位內的相對進度（0~1）
            double range = (double)RawDataMax - (double)RawDataMin;
            double withinLevel = range <= 0.0 ? 0.0 : (rawValue - RawDataMin) / range;
            withinLevel = Math.Max(0.0, Math.Min(1.0, withinLevel));

            // 合併計算總亮度百分比
            double percent = (levelIndex + withinLevel) / totalLevels * 100.0;
            percent = Math.Max(0.0, Math.Min(100.0, percent));
            PercentValue = ((int)Math.Round(percent)).ToString(CultureInfo.InvariantCulture);
        }

        // ── 燈泡亮度渲染 ───────────────────────────────────────────────────
        private void UpdateBulbBrightness()
        {
            // 元件可能還未 InitializeComponent 完成
            if (GlassBulb == null) return;

            double percent;
            if (!double.TryParse(PercentValue, NumberStyles.Float, CultureInfo.InvariantCulture, out percent) &&
                !double.TryParse(PercentValue, NumberStyles.Float, CultureInfo.CurrentCulture, out percent))
                percent = 0.0;
            percent = Math.Max(0.0, Math.Min(100.0, percent));
            double t = percent / 100.0;

            // ── MinBrightness 線性重映射 ──────────────────────────────────
            // t_visual = MinBrightness + t_raw × (1 - MinBrightness)
            // MinBrightness=0.05 → 實際亮度範圍 5%～100%
            // MinBrightness=0    → 實際亮度範圍 0%～100%（無底限）
            double minB = Math.Max(0.0, Math.Min(1.0, MinBrightness));
            t = minB + t * (1.0 - minB);

            SolidColorBrush sb = ThemeColor as SolidColorBrush;
            Color tc = (sb != null) ? sb.Color : Colors.White;
            byte r = tc.R, g = tc.G, b = tc.B;

            // ── 腔體底色 RadialGradient（柔和中心填色）──
            double c0 = Math.Max(0.03, t * 0.28);
            double c1 = Math.Max(0.01, t * 0.16);
            double c2 = Math.Max(0.00, t * 0.07);
            RadialGradientBrush cavBrush = new RadialGradientBrush();
            cavBrush.Center        = new Point(0.5, 0.45);
            cavBrush.GradientOrigin = new Point(0.5, 0.45);
            cavBrush.RadiusX       = 0.55;
            cavBrush.RadiusY       = 0.55;
            cavBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c0 * 255), r, g, b), 0.0));
            cavBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c1 * 255), r, g, b), 0.6));
            cavBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c2 * 255), r, g, b), 1.0));
            CavityFill.Fill = cavBrush;

            // ── 腔體漫散光（中心填滿彩色，對應參考圖風格）──
            RadialGradientBrush cavOuterBrush = new RadialGradientBrush();
            cavOuterBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(Math.Min(0.88, t * 1.0) * 255), r, g, b), 0.0));
            cavOuterBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(Math.Min(0.60, t * 0.75) * 255), r, g, b), 0.50));
            cavOuterBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            CavGlowOuter.Fill = cavOuterBrush;

            // ── 腔體亮核（中心最亮，向外漸淡）──
            RadialGradientBrush cavCoreBrush = new RadialGradientBrush();
            cavCoreBrush.Center         = new Point(0.5, 0.42);
            cavCoreBrush.GradientOrigin = new Point(0.5, 0.42);
            cavCoreBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(Math.Min(0.95, t * 1.10) * 255), r, g, b), 0.0));
            cavCoreBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(Math.Min(0.65, t * 0.80) * 255), r, g, b), 0.45));
            cavCoreBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            CavGlowCore.Fill = cavCoreBrush;

            // ── 燈絲：依照度檔位離散分級，渲染在最頂層（無光暈）──
            int currentLight;
            if (!int.TryParse(LightLevel, out currentLight))
                currentLight = LightLevelMin;
            currentLight = Math.Max(LightLevelMin, Math.Min(LightLevelMax, currentLight));

            int totalLevels = LightLevelMax - LightLevelMin + 1;
            if (totalLevels < 1) totalLevels = 1;
            int levelIndex = currentLight - LightLevelMin;  // 0-based

            // 離散亮度比例：檔位 1→1/n, 2→2/n, 3→3/n
            double filT = (levelIndex + 1.0) / totalLevels;

            // 燈絲：三個維度都隨檔位明顯變化
            // lerp 係數：0.30→0.55→0.80（檔位越高越白越亮）
            double lerpW = 0.25 + filT * 0.55;
            byte fR    = (byte)(r + (255 - r) * lerpW);
            byte fG    = (byte)(g + (255 - g) * lerpW);
            byte fBlue = (byte)(b + (255 - b) * lerpW);
            // 透明度：0.35→0.68→1.00（Level 1 明顯暗，Level 3 全亮）
            byte fA    = (byte)(filT * 255);
            var filStroke = new SolidColorBrush(Color.FromArgb(fA, fR, fG, fBlue));
            // 粗細：1.2→1.8→2.4（一眼可見的差距）
            double filThickness = 0.6 + filT * 1.8;

            // 內層 FilamentCoil 透明（不再使用，避免跟光暈混在一起）
            FilamentCoil.Stroke = new SolidColorBrush(Colors.Transparent);

            // 頂層 FilamentTopLayer 負責顯示，在所有 glow 之上
            if (FilamentTopLayer != null)
            {
                FilamentTopLayer.Stroke          = filStroke;
                FilamentTopLayer.StrokeThickness = filThickness;
            }

            // 燈絲白色光暈（寬線 + BlurEffect，疊在 FilamentTopLayer 之下）
            if (FilamentGlow != null)
            {
                // 大量 lerp 向白色，營造白熱光暈感
                double glerpW = 0.55 + filT * 0.45;   // 0.73 → 0.82 → 1.0
                byte gR    = (byte)(r + (255 - r) * glerpW);
                byte gG    = (byte)(g + (255 - g) * glerpW);
                byte gBlue = (byte)(b + (255 - b) * glerpW);
                byte gA    = (byte)(filT * 180);        // 隨檔位由暗到亮
                FilamentGlow.Stroke          = new SolidColorBrush(Color.FromArgb(gA, gR, gG, gBlue));
                FilamentGlow.StrokeThickness = filThickness * 3.5; // 比線條寬 3.5x，配合 Blur 擴散
            }

            // ── 玻璃燈泡外殼：亮度越高越透明，讓腔體彩色光芒穿透 ──
            // t=0 → alpha=175 (深暗), t=1 → alpha=18 (幾乎全透)
            GlassBulb.Stroke = new SolidColorBrush(Colors.Transparent);
            byte glassAlpha = (byte)((1.0 - t * 0.90) * 175);
            GlassBulb.Fill = new SolidColorBrush(Color.FromArgb(glassAlpha, 22, 28, 42));

            // ── 外部光暈（四層 RadialGradient）──
            double a1 = Math.Min(1.0,  t * 1.20);   // 近層：最亮
            double a2 = Math.Min(1.0,  t * 1.10);   // 中層
            double a3 = Math.Min(0.90, t * 1.00);   // 遠層
            double a4 = Math.Min(0.55, t * 0.65);   // 環境層：最遠

            // 近層：自然中心最亮，向外柔和擴散
            GlowNear.Fill = new RadialGradientBrush(
                Color.FromArgb((byte)(a1 * 255), r, g, b), Colors.Transparent);

            // 中層：3-stop，亮度維持到 40% 才開始消退
            RadialGradientBrush midBrush = new RadialGradientBrush();
            midBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a2 * 255), r, g, b), 0.0));
            midBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a2 * 255), r, g, b), 0.35));
            midBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            GlowMid.Fill = midBrush;

            // 遠層：從中心就開始，大範圍柔和擴散
            RadialGradientBrush farBrush = new RadialGradientBrush();
            farBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a3 * 255), r, g, b), 0.0));
            farBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a3 * 255), r, g, b), 0.30));
            farBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            GlowFar.Fill = farBrush;

            // ── 玻璃輪廓光暈 ────────────────────────────────────────────────
            if (GlassBulbGlow != null)
            {
                // 大量 lerp 向白色，亮度隨 t 增強
                double glassLerpW = 0.50 + t * 0.50;          // 0.54 → 1.0
                byte glR    = (byte)(r + (255 - r) * glassLerpW);
                byte glG    = (byte)(g + (255 - g) * glassLerpW);
                byte glBlue = (byte)(b + (255 - b) * glassLerpW);
                byte glA    = (byte)(Math.Min(1.0, t * 1.1) * 180); // 最高 180
                GlassBulbGlow.Stroke = new SolidColorBrush(Color.FromArgb(glA, glR, glG, glBlue));
            }

            // 環境層：最大範圍，柔和漫射
            RadialGradientBrush ambientBrush = new RadialGradientBrush();
            ambientBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a4 * 255), r, g, b), 0.0));
            ambientBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a4 * 255), r, g, b), 0.25));
            ambientBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            GlowAmbient.Fill = ambientBrush;
        }
    }
}
