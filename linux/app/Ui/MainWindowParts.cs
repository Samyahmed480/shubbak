using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Shubbak.Design;

namespace Shubbak.Ui
{
    // The Ubuntu window. Same design, same steps, same colours and same order as the
    // Windows build: every colour, size and shared label comes from shared/UiSpec.cs,
    // so a design change made there shows up on both platforms.
    public partial class MainWindow : Window
    {
        internal const string AppVersion = "10.10.6";

        static Color C(int argb) { return Color.FromUInt32(unchecked((uint)argb)); }
        static IBrush Br(int argb) { return new SolidColorBrush(C(argb)); }
        static readonly FontFamily UiFont = new FontFamily("Noto Sans Arabic, DejaVu Sans");
        static readonly FontFamily MonoFont = new FontFamily("DejaVu Sans Mono, monospace");

        static readonly IBrush BgBrush = Br(Palette.Bg);
        static readonly IBrush CardBrush = Br(Palette.Card);
        static readonly IBrush CardBorderBrush = Br(Palette.CardBorder);
        static readonly IBrush FieldBrush = Br(Palette.Field);
        static readonly IBrush FieldBorderBrush = Br(Palette.FieldBorder);
        static readonly IBrush SidebarBrush = Br(Palette.Sidebar);
        static readonly IBrush TextBrush = Br(Palette.Text);
        static readonly IBrush MutedBrush = Br(Palette.Muted);
        static readonly IBrush HintBrush = Br(Palette.Hint);
        static readonly IBrush BlueBrush = Br(Palette.Blue);
        static readonly IBrush OnBlueBrush = Br(Palette.OnBlue);
        static readonly IBrush SelectedBrush = Br(Palette.Selected);
        static readonly IBrush NoteBrush = Br(Palette.Note);
        static readonly IBrush GreenBrush = Br(Palette.Green);
        static readonly IBrush RedBrush = Br(Palette.Red);
        static readonly IBrush OrangeBrush = Br(Palette.Orange);

        // ---------- small builders ----------

        static TextBlock Txt(string text, double size, IBrush color, bool bold = false)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = UiFont,
                FontSize = size,
                Foreground = color,
                FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Right
            };
        }

        static TextBlock Label(string text) { return Txt(text, TypeScale.FieldLabel, MutedBrush, true); }

        static Control Pill(string text)
        {
            return new Border
            {
                Background = Br(Palette.PillFill),
                BorderBrush = Br(Palette.PillBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 2, 9, 3),
                Child = Txt(text, TypeScale.Pill, Br(Palette.PillText), true)
            };
        }

        static Border Card(double width = Metrics.PageWidth, double height = double.NaN)
        {
            return new Border
            {
                Width = width,
                Height = height,
                Background = CardBrush,
                BorderBrush = CardBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(Metrics.CardRadius),
                Padding = new Thickness(14, 14, 14, 14),
                HorizontalAlignment = HorizontalAlignment.Right
            };
        }

        static Border NoteBar(string text)
        {
            return new Border
            {
                Background = NoteBrush,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Child = Txt(text, TypeScale.Note, MutedBrush)
            };
        }

        static TextBox MakeBox(string watermark, bool password = false)
        {
            return new TextBox
            {
                Watermark = watermark,
                FontFamily = UiFont,
                FontSize = 11,
                Background = FieldBrush,
                Foreground = TextBrush,
                BorderBrush = FieldBorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                MinHeight = 32,
                CaretBrush = BlueBrush,
                PasswordChar = password ? '●' : '\0'
            };
        }

        static Button MakeButton(string text)
        {
            return new Button
            {
                Content = Txt(text, TypeScale.SecondaryButton, TextBrush, true),
                Background = Br(Palette.Field),
                BorderBrush = FieldBorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 6, 14, 6),
                CornerRadius = new CornerRadius(6),
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
        }

        // ---------- painted background (glow + faint grid, like the Windows page) ----------

        sealed class Backdrop : Control
        {
            public override void Render(DrawingContext ctx)
            {
                Rect r = new Rect(Bounds.Size);
                if (r.Width <= 0 || r.Height <= 0) return;
                ctx.FillRectangle(BgBrush, r);

                double glowH = Math.Min(260, r.Height);
                if (glowH > 4)
                {
                    LinearGradientBrush glow = new LinearGradientBrush
                    {
                        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                        GradientStops =
                        {
                            new GradientStop(C(Palette.BgGlow), 0),
                            new GradientStop(C(Palette.Bg), 1)
                        }
                    };
                    ctx.FillRectangle(glow, new Rect(0, 0, r.Width, glowH));
                }

                Pen grid = new Pen(Br(Palette.GridLine), 1);
                for (double x = 0; x < r.Width; x += 44) ctx.DrawLine(grid, new Point(x, 0), new Point(x, r.Height));
                for (double y = 0; y < r.Height; y += 44) ctx.DrawLine(grid, new Point(0, y), new Point(r.Width, y));
            }
        }

        // ---------- option card (radio behaviour inside a group) ----------

        sealed class OptionCard : Border
        {
            readonly TextBlock titleBlock;
            readonly TextBlock subBlock;
            readonly Border circle;
            readonly Border dot;
            bool selected;
            public event Action Chosen;

            public OptionCard(string title, string sub, double width, double height, bool enabled = true)
            {
                Width = width;
                Height = height;
                CornerRadius = new CornerRadius(Metrics.OptionRadius);
                BorderThickness = new Thickness(1);
                Padding = new Thickness(12, 10, 12, 10);
                Cursor = enabled ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) : Avalonia.Input.Cursor.Default;
                Opacity = enabled ? 1 : 0.45;

                titleBlock = Txt(title, TypeScale.OptionTitle, TextBrush, true);
                subBlock = Txt(sub, TypeScale.OptionSub, HintBrush);
                dot = new Border
                {
                    Width = 7, Height = 7, CornerRadius = new CornerRadius(4),
                    Background = BlueBrush, IsVisible = false,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                circle = new Border
                {
                    Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(2), BorderBrush = Br(Palette.NavCircle),
                    VerticalAlignment = VerticalAlignment.Top, Child = dot
                };

                DockPanel row = new DockPanel { LastChildFill = true };
                DockPanel.SetDock(circle, Dock.Right);
                row.Children.Add(circle);
                row.Children.Add(titleBlock);

                StackPanel body = new StackPanel { Spacing = 6 };
                body.Children.Add(row);
                body.Children.Add(subBlock);
                Child = body;

                if (enabled) PointerPressed += (s, e) => { Chosen?.Invoke(); };
                Paint();
            }

            public bool Selected
            {
                get { return selected; }
                set { selected = value; Paint(); }
            }

            void Paint()
            {
                Background = selected ? SelectedBrush : CardBrush;
                BorderBrush = selected ? BlueBrush : CardBorderBrush;
                BorderThickness = new Thickness(selected ? 1.6 : 1);
                circle.BorderBrush = selected ? BlueBrush : Br(Palette.NavCircle);
                dot.IsVisible = selected;
            }
        }

        // ---------- sidebar step item ----------

        sealed class NavItem : Border
        {
            readonly TextBlock labelBlock;
            readonly Border circle;
            readonly TextBlock mark;
            readonly Border activeBar;
            bool active, done, enabled = true;

            public NavItem(string text, int number)
            {
                Height = Metrics.NavHeight;
                CornerRadius = new CornerRadius(7);
                Margin = new Thickness(10, 2, 10, 2);
                Background = SidebarBrush;

                mark = Txt(number.ToString(), 8.25, HintBrush);
                mark.TextAlignment = TextAlignment.Center;
                mark.HorizontalAlignment = HorizontalAlignment.Center;
                mark.VerticalAlignment = VerticalAlignment.Center;

                circle = new Border
                {
                    Width = 20, Height = 20, CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(1), BorderBrush = Br(Palette.NavCircle),
                    Child = mark, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };

                labelBlock = Txt(text, TypeScale.Nav, MutedBrush);
                labelBlock.VerticalAlignment = VerticalAlignment.Center;

                activeBar = new Border
                {
                    Width = 3, Background = BlueBrush, IsVisible = false,
                    CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 9, 6, 9)
                };

                DockPanel row = new DockPanel { LastChildFill = true };
                DockPanel.SetDock(circle, Dock.Right);
                DockPanel.SetDock(activeBar, Dock.Left);
                row.Children.Add(circle);
                row.Children.Add(activeBar);
                row.Children.Add(labelBlock);
                Child = row;
            }

            public bool IsStepEnabled
            {
                get { return enabled; }
                set { enabled = value; Opacity = value ? 1 : 0.4; }
            }

            public bool ActiveItem { get { return active; } set { active = value; Paint(); } }
            public bool Done { get { return done; } set { done = value; Paint(); } }

            void Paint()
            {
                Background = active ? SelectedBrush : SidebarBrush;
                activeBar.IsVisible = active;
                labelBlock.Foreground = active ? TextBrush : MutedBrush;
                labelBlock.FontWeight = active ? FontWeight.Bold : FontWeight.Normal;

                if (done && !active)
                {
                    circle.BorderBrush = Br(Palette.Green);
                    circle.Background = Br(unchecked((int)0xFF0D3026));
                    mark.Text = "✓";
                    mark.Foreground = GreenBrush;
                }
                else
                {
                    circle.BorderBrush = active ? BlueBrush : Br(Palette.NavCircle);
                    circle.Background = Brushes.Transparent;
                    mark.Foreground = active ? BlueBrush : HintBrush;
                }
            }
        }
    }
}
