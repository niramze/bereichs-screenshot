using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BereichsScreenshotTool
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private const uint InputKeyboard = 1;
        private const uint KeyEventFExtendedKey = 0x0001;
        private const uint KeyEventFKeyUp = 0x0002;
        private const uint KeyEventFScanCode = 0x0008;
        private const uint MapVkToVsc = 0;
        private const ushort VkRight = 0x27;

        private readonly Button selectAreaButton;
        private readonly Button chooseFolderButton;
        private readonly Button startButton;
        private readonly Button emergencyStopButton;
        private readonly Button resetButton;
        private readonly Label selectedAreaLabel;
        private readonly Label folderLabel;
        private readonly Label statusLabel;
        private readonly NumericUpDown repeatCountInput;
        private readonly NotifyIcon notifyIcon;
        private Rectangle selectedArea;
        private string outputFolder = string.Empty;
        private bool isRunning;
        private bool stopRequested;

        public MainForm()
        {
            Text = "Bereichs-Screenshot";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            ShowInTaskbar = true;
            ClientSize = new Size(650, 285);
            Font = SystemFonts.MessageBoxFont;

            notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "Bereichs-Screenshot",
                Visible = true
            };
            notifyIcon.DoubleClick += NotifyIcon_DoubleClick;

            var titleLabel = new Label
            {
                Text = "Automatischer Screenshot eines festen Bereichs",
                Location = new Point(20, 20),
                Size = new Size(600, 24),
                Font = new Font(Font, FontStyle.Bold)
            };

            selectAreaButton = new Button
            {
                Text = "Bereich auswählen",
                Location = new Point(20, 60),
                Size = new Size(160, 32)
            };
            selectAreaButton.Click += SelectAreaButton_Click;
            selectAreaButton.Text = "Bereich auswählen";
            selectAreaButton.Size = new Size(170, 34);

            selectedAreaLabel = new Label
            {
                Text = "Noch kein Bereich ausgewählt.",
                Location = new Point(200, 66),
                Size = new Size(330, 24)
            };
            selectedAreaLabel.Text = "Noch kein Bereich ausgewählt.";
            selectedAreaLabel.Location = new Point(210, 66);
            selectedAreaLabel.Size = new Size(410, 24);

            chooseFolderButton = new Button
            {
                Text = "Speicherort wählen",
                Location = new Point(20, 108),
                Size = new Size(160, 32)
            };
            chooseFolderButton.Click += ChooseFolderButton_Click;
            chooseFolderButton.Text = "Speicherort wählen";
            chooseFolderButton.Size = new Size(170, 34);

            folderLabel = new Label
            {
                Text = "Noch kein Speicherort ausgewählt.",
                Location = new Point(200, 114),
                Size = new Size(330, 40)
            };
            folderLabel.Text = "Noch kein Speicherort ausgewählt.";
            folderLabel.Location = new Point(210, 114);
            folderLabel.Size = new Size(410, 40);

            var repeatLabel = new Label
            {
                Text = "Wiederholungen:",
                Location = new Point(20, 167),
                Size = new Size(120, 24)
            };

            repeatCountInput = new NumericUpDown
            {
                Location = new Point(145, 165),
                Size = new Size(90, 24),
                Minimum = 1,
                Maximum = 10000,
                Value = 1
            };

            startButton = new Button
            {
                Text = "Start",
                Location = new Point(20, 215),
                Size = new Size(120, 36),
                Enabled = false
            };
            startButton.Click += StartButton_Click;

            emergencyStopButton = new Button
            {
                Text = "Not-Stopp",
                Location = new Point(155, 215),
                Size = new Size(120, 36),
                Enabled = false
            };
            emergencyStopButton.Click += EmergencyStopButton_Click;

            resetButton = new Button
            {
                Text = "Reset",
                Location = new Point(290, 215),
                Size = new Size(120, 36)
            };
            resetButton.Click += ResetButton_Click;

            statusLabel = new Label
            {
                Text = "Bereit.",
                Location = new Point(430, 222),
                Size = new Size(190, 24)
            };

            Controls.Add(titleLabel);
            Controls.Add(selectAreaButton);
            Controls.Add(selectedAreaLabel);
            Controls.Add(chooseFolderButton);
            Controls.Add(folderLabel);
            Controls.Add(repeatLabel);
            Controls.Add(repeatCountInput);
            Controls.Add(startButton);
            Controls.Add(emergencyStopButton);
            Controls.Add(resetButton);
            Controls.Add(statusLabel);

            FormClosing += MainForm_FormClosing;
        }

        private void SelectAreaButton_Click(object sender, EventArgs e)
        {
            using (var overlay = new SelectionOverlayForm())
            {
                if (overlay.ShowDialog(this) == DialogResult.OK)
                {
                    selectedArea = overlay.SelectedArea;
                    selectedAreaLabel.Text = string.Format(
                        "X={0}, Y={1}, Breite={2}, Höhe={3}",
                        selectedArea.X,
                        selectedArea.Y,
                        selectedArea.Width,
                        selectedArea.Height);
                    selectedAreaLabel.Text = string.Format(
                        "X={0}, Y={1}, Breite={2}, Höhe={3}",
                        selectedArea.X,
                        selectedArea.Y,
                        selectedArea.Width,
                        selectedArea.Height);
                    statusLabel.Text = "Bereich gespeichert.";
                    UpdateButtonState();
                }
            }
        }

        private void ChooseFolderButton_Click(object sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Bitte Speicherort für die PNG-Dateien auswählen";
                dialog.ShowNewFolderButton = true;
                dialog.Description = "Bitte Speicherort für die PNG-Dateien auswählen";

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    outputFolder = dialog.SelectedPath;
                    folderLabel.Text = outputFolder;
                    statusLabel.Text = "Speicherort gespeichert.";
                    UpdateButtonState();
                }
            }
        }

        private async void StartButton_Click(object sender, EventArgs e)
        {
            if (isRunning)
            {
                return;
            }

            isRunning = true;
            stopRequested = false;
            statusLabel.Text = "Läuft...";
            UpdateButtonState();

            WindowState = FormWindowState.Minimized;
            await Task.Delay(400);

            var total = (int)repeatCountInput.Value;
            var finishedCount = 0;
            var completedNormally = false;

            try
            {
                for (var index = 1; index <= total; index++)
                {
                    if (stopRequested)
                    {
                        break;
                    }

                    var filePath = Path.Combine(
                        outputFolder,
                        string.Format("Screenshot_{0:yyyy-MM-dd_HH-mm-ss}_{1:000}.png", DateTime.Now, index));

                    CaptureSelectedArea(filePath);
                    finishedCount++;
                    statusLabel.Text = string.Format("{0} von {1} gespeichert.", finishedCount, total);
                    SendRealRightArrowKey();

                    if (index < total)
                    {
                        await Task.Delay(800);
                    }
                }

                completedNormally = !stopRequested && finishedCount == total;
            }
            catch (Exception ex)
            {
                RestoreWindow();
                MessageBox.Show(
                    this,
                    "Fehler beim Erstellen der Screenshots:\r\n\r\n" + ex.Message,
                    "Fehler",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                isRunning = false;
                stopRequested = false;
                UpdateButtonState();

                if (completedNormally)
                {
                    statusLabel.Text = "Vorgang abgeschlossen.";
                    ShowFinishedNotification(
                        "Fertig",
                        string.Format("{0} Screenshot(s) wurden gespeichert.", finishedCount));
                }
                else if (finishedCount > 0)
                {
                    statusLabel.Text = "Vorgang gestoppt.";
                    ShowFinishedNotification(
                        "Gestoppt",
                        string.Format("Der Vorgang wurde nach {0} Screenshot(s) beendet.", finishedCount));
                }
                else
                {
                    statusLabel.Text = "Vorgang abgebrochen.";
                    ShowFinishedNotification(
                        "Abgebrochen",
                        "Es wurde kein Screenshot gespeichert.");
                }
            }
        }

        private void EmergencyStopButton_Click(object sender, EventArgs e)
        {
            if (!isRunning)
            {
                return;
            }

            stopRequested = true;
            statusLabel.Text = "Not-Stopp angefordert...";
        }

        private void ResetButton_Click(object sender, EventArgs e)
        {
            if (isRunning)
            {
                return;
            }

            selectedArea = Rectangle.Empty;
            outputFolder = string.Empty;
            repeatCountInput.Value = 1;
            selectedAreaLabel.Text = "Noch kein Bereich ausgewählt.";
            folderLabel.Text = "Noch kein Speicherort ausgewählt.";
            statusLabel.Text = "Zurückgesetzt.";
            selectedAreaLabel.Text = "Noch kein Bereich ausgewählt.";
            folderLabel.Text = "Noch kein Speicherort ausgewählt.";
            statusLabel.Text = "Zurückgesetzt.";
            UpdateButtonState();
        }

        private void NotifyIcon_DoubleClick(object sender, EventArgs e)
        {
            RestoreWindow();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
        }

        private void CaptureSelectedArea(string filePath)
        {
            using (var bitmap = new Bitmap(selectedArea.Width, selectedArea.Height))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(selectedArea.Location, Point.Empty, selectedArea.Size);
                }

                bitmap.Save(filePath, ImageFormat.Png);
            }
        }

        private void ShowFinishedNotification(string title, string message)
        {
            SystemSounds.Asterisk.Play();
            notifyIcon.BalloonTipTitle = title;
            notifyIcon.BalloonTipText = message;
            notifyIcon.BalloonTipIcon = ToolTipIcon.Info;
            notifyIcon.ShowBalloonTip(4000);
        }

        private void RestoreWindow()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void UpdateButtonState()
        {
            var isReady = selectedArea.Width > 0
                && selectedArea.Height > 0
                && !string.IsNullOrWhiteSpace(outputFolder);

            startButton.Enabled = !isRunning && isReady;
            emergencyStopButton.Enabled = isRunning;
            resetButton.Enabled = !isRunning;
            selectAreaButton.Enabled = !isRunning;
            chooseFolderButton.Enabled = !isRunning;
            repeatCountInput.Enabled = !isRunning;
        }

        private static void SendRealRightArrowKey()
        {
            var scanCode = (ushort)MapVirtualKey(VkRight, MapVkToVsc);
            var inputs = new[]
            {
                new INPUT
                {
                    type = InputKeyboard,
                    U = new InputUnion
                    {
                        ki = new KEYBDINPUT
                        {
                            wVk = 0,
                            wScan = scanCode,
                            dwFlags = KeyEventFScanCode | KeyEventFExtendedKey
                        }
                    }
                },
                new INPUT
                {
                    type = InputKeyboard,
                    U = new InputUnion
                    {
                        ki = new KEYBDINPUT
                        {
                            wVk = 0,
                            wScan = scanCode,
                            dwFlags = KeyEventFScanCode | KeyEventFExtendedKey | KeyEventFKeyUp
                        }
                    }
                }
            };

            var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
            if (sent != inputs.Length)
            {
                var errorCode = Marshal.GetLastWin32Error();
                throw new InvalidOperationException(
                    string.Format(
                        "Die Pfeiltaste Rechts konnte nicht an Windows gesendet werden. Windows-Fehlercode: {0}",
                        errorCode));
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;

            [FieldOffset(0)]
            public KEYBDINPUT ki;

            [FieldOffset(0)]
            public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }
    }

    internal sealed class SelectionOverlayForm : Form
    {
        private Point selectionStart;
        private Rectangle currentSelection;
        private bool isSelecting;

        public Rectangle SelectedArea { get; private set; }

        public SelectionOverlayForm()
        {
            var virtualScreen = SystemInformation.VirtualScreen;
            Bounds = virtualScreen;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            Opacity = 0.25;
            Cursor = Cursors.Cross;
            KeyPreview = true;

            MouseDown += SelectionOverlayForm_MouseDown;
            MouseMove += SelectionOverlayForm_MouseMove;
            MouseUp += SelectionOverlayForm_MouseUp;
            KeyDown += SelectionOverlayForm_KeyDown;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (currentSelection.Width <= 0 || currentSelection.Height <= 0)
            {
                return;
            }

            using (var fillBrush = new SolidBrush(Color.FromArgb(70, Color.DodgerBlue)))
            using (var borderPen = new Pen(Color.White, 2))
            {
                e.Graphics.FillRectangle(fillBrush, currentSelection);
                e.Graphics.DrawRectangle(borderPen, currentSelection);
            }
        }

        private void SelectionOverlayForm_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            isSelecting = true;
            selectionStart = e.Location;
            currentSelection = new Rectangle(e.Location, Size.Empty);
            Invalidate();
        }

        private void SelectionOverlayForm_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isSelecting)
            {
                return;
            }

            currentSelection = BuildRectangle(selectionStart, e.Location);
            Invalidate();
        }

        private void SelectionOverlayForm_MouseUp(object sender, MouseEventArgs e)
        {
            if (!isSelecting)
            {
                return;
            }

            isSelecting = false;
            currentSelection = BuildRectangle(selectionStart, e.Location);

            if (currentSelection.Width < 5 || currentSelection.Height < 5)
            {
                currentSelection = Rectangle.Empty;
                Invalidate();
                return;
            }

            var virtualScreen = SystemInformation.VirtualScreen;
            SelectedArea = new Rectangle(
                virtualScreen.X + currentSelection.X,
                virtualScreen.Y + currentSelection.Y,
                currentSelection.Width,
                currentSelection.Height);

            DialogResult = DialogResult.OK;
            Close();
        }

        private void SelectionOverlayForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        private static Rectangle BuildRectangle(Point start, Point end)
        {
            return new Rectangle(
                Math.Min(start.X, end.X),
                Math.Min(start.Y, end.Y),
                Math.Abs(start.X - end.X),
                Math.Abs(start.Y - end.Y));
        }
    }
}
