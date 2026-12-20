using System;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Shubbak.Design;

namespace Shubbak.Ui
{
    // Linux twin of the customer-facing Shubbak-HWID.exe window: same size, same colours,
    // same texts, same RTL layout as tools/hwid/HwidTool.cs (WinForms). It exists so the
    // window can be reviewed and screenshotted on Linux; the file that ships to customers
    // is the Windows one. Opened with:  shubbak --hwid-gui
    public sealed class HwidWindow : Window
    {
        static readonly Color BgC = Color.FromArgb(255, 8, 20, 36);
        static readonly Color FieldC = Color.FromArgb(255, 9, 26, 47);
        static readonly Color TextC = Color.FromArgb(255, 230, 241, 255);
        static readonly Color MutedC = Color.FromArgb(255, 143, 169, 196);
        static readonly Color BlueC = Color.FromArgb(255, 78, 161, 255);
        static readonly Color GreenC = Color.FromArgb(255, 70, 200, 140);
        static readonly Color RedC = Color.FromArgb(255, 255, 106, 90);
        static readonly Color BtnC = Color.FromArgb(255, 20, 70, 120);

        readonly string id;
        readonly TextBox idBox;
        readonly TextBlock state;
        readonly Button copyBtn;

        public HwidWindow() : this(HwidLinux.Id()) { }

        public HwidWindow(string id)
        {
            this.id = id ?? "";
            bool ok = this.id.Length > 0;

            Title = "بصمة الجهاز — شبّاك";
            Width = 470;
            Height = 300;
            CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(BgC);
            FlowDirection = FlowDirection.RightToLeft;
            FontFamily = new FontFamily(Fonts.Ui);

            // Absolute coordinates, like the WinForms SetBounds calls: the canvas stays LTR
            // and every Arabic text block carries its own RTL direction.
            Canvas c = new Canvas { Width = 470, Height = 300, FlowDirection = FlowDirection.LeftToRight };

            TextBlock title = Text("بصمة الجهاز", 21, BlueC, true);
            Canvas.SetLeft(title, 24); Canvas.SetTop(title, 22);
            c.Children.Add(title);

            TextBlock sub = Text(ok ? "الرقم ده بيخص الجهاز اللي الأداة شغالة عليه." : "الأداة دي بتقرا بصمة الجهاز عشان المطوّر يربط النسخة بيه.", 12.5, MutedC, false);
            sub.Width = 422; sub.TextWrapping = TextWrapping.NoWrap;
            Canvas.SetLeft(sub, 24); Canvas.SetTop(sub, 58);
            c.Children.Add(sub);

            idBox = new TextBox
            {
                Text = ok ? this.id : "— — — —",
                IsReadOnly = true,
                TextAlignment = TextAlignment.Center,
                FontFamily = new FontFamily("Consolas, DejaVu Sans Mono, monospace"),
                FontSize = 25,
                FontWeight = FontWeight.Bold,
                Background = new SolidColorBrush(FieldC),
                Foreground = new SolidColorBrush(ok ? TextC : MutedC),
                BorderBrush = new SolidColorBrush(BlueC),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 4, 6, 4),
                Width = 422,
                Height = 54
            };
            Canvas.SetLeft(idBox, 24); Canvas.SetTop(idBox, 96);
            c.Children.Add(idBox);

            state = Text(ok
                ? "دوس «نسخ الرقم» وابعته للمطوّر على واتساب أو إيميل."
                : "مقدرتش أقرا سيريال القرص ولا الماذربورد.\nشغّل الأداة على الجهاز نفسه (مش جوه جهاز وهمي).",
                12, ok ? GreenC : RedC, true);
            state.Width = 422;
            state.TextWrapping = TextWrapping.Wrap;
            Canvas.SetLeft(state, 24); Canvas.SetTop(state, 164);
            c.Children.Add(state);

            copyBtn = Button("نسخ الرقم", 140, 40, BtnC, Colors.White);
            copyBtn.IsEnabled = ok;
            copyBtn.Click += (s, e) => CopyId();
            Canvas.SetLeft(copyBtn, 306); Canvas.SetTop(copyBtn, 214);
            c.Children.Add(copyBtn);

            Button close = Button("إغلاق", 110, 40, FieldC, BlueC);
            close.Click += (s, e) => Close();
            Canvas.SetLeft(close, 24); Canvas.SetTop(close, 214);
            c.Children.Add(close);

            Border rule = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(255, 30, 58, 92)),
                Width = 422,
                Height = 1
            };
            Canvas.SetLeft(rule, 24); Canvas.SetTop(rule, 266);
            c.Children.Add(rule);

            TextBlock footer = Text(Copy.DefaultCredit + "  •  " + Copy.DefaultPhone, 11, MutedC, false);
            footer.Width = 422;
            footer.TextAlignment = TextAlignment.Center;
            Canvas.SetLeft(footer, 24); Canvas.SetTop(footer, 272);
            c.Children.Add(footer);

            Content = c;
        }

        static TextBlock Text(string text, double size, Color color, bool bold)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
                Foreground = new SolidColorBrush(color),
                FlowDirection = FlowDirection.RightToLeft,
                TextAlignment = TextAlignment.Right
            };
        }

        static Button Button(string text, double w, double h, Color back, Color fore)
        {
            return new Button
            {
                Content = new TextBlock
                {
                    Text = text,
                    FontSize = 13,
                    FontWeight = FontWeight.Bold,
                    Foreground = new SolidColorBrush(fore),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                },
                Background = new SolidColorBrush(back),
                BorderBrush = new SolidColorBrush(BlueC),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Width = w,
                Height = h,
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        async void CopyId()
        {
            try
            {
                IClipboard clip = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clip == null) throw new InvalidOperationException("no clipboard");
                await clip.SetTextAsync(id);
                copyBtn.Content = Text("اتنسخ ✓", 13, Colors.White, true);
                state.Foreground = new SolidColorBrush(GreenC);
                state.Text = "اتنسخ. الصقه في واتساب أو إيميل وابعته للمطوّر.";
            }
            catch
            {
                state.Foreground = new SolidColorBrush(RedC);
                state.Text = "مقدرتش أنسخ لوحده. علّم على الرقم فوق وانسخه بـCtrl+C.";
                idBox.Focus();
                idBox.SelectAll();
            }
        }
    }
}
