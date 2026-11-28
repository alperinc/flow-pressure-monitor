using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Management;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using AquaTest.Profinet;
using AquaTest.Properties;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AquaTest;

public class Form1 : Form
{
	public static class myPrinters
	{
		[DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
		public static extern bool SetDefaultPrinter(string Name);
	}

	private PLC plc = null;

	private WebView2 webView;

	private bool webReady = false;

	private string plcIp = "192.168.0.1";

	private bool autoConnect = false;

	private bool silentConnect = false;

	private Timer autoTimer;

	[DllImport("user32.dll")]
	private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	private const int WM_NCLBUTTONDOWN = 161;

	private const int HTCAPTION = 2;

	private ExceptionCode errCode;

	private double i;

	private double a;

	private double b;

	private double c;

	private double ef;

	private double eg;

	private double eh;

	private double ei;

	private double ej;

	private double ek;

	private double el;

	private double em;

	private int d;

	private IContainer components = null;

	private Timer timer1;

	private Button button1;

	private PrintDocument MyPrintDocument;

	private ListBox listBox1;

	private TextBox textBox1;

	private Timer timer2;

	private Button btnConnection_click;

	private Button btnDisconnection;

	private TextBox textBox2;

	private TextBox textBox3;

	private StatusStrip statusStrip1;

	private Chart chart1;

	private Label label1;

	private Label label2;

	private Label label3;

	private Label label4;

	private Timer timer3;

	private ToolStripProgressBar toolStripProgressBar1;

	private ToolStripStatusLabel toolStripStatusLabel1;

	private PictureBox pictureBox1;

	private PictureBox pictureBox4;

	private ProgressBar progressBar1;

	private Timer timer4;

	private Label label5;

	private TextBox textBox4;

	private Label label6;

	private Chart chart2;

	private Chart chart3;

	private CheckBox checkBox1;

	private CheckBox checkBox2;

	private CheckBox checkBox3;

	private Panel panel1;

	private Panel panel2;

	private Panel panel3;

	private PictureBox pictureBox2;

	private Panel panel4;

	private Label label7;

	private TextBox textBox6;

	private TextBox textBox5;

	private Button button4;

	private Label label8;

	private Label label9;

	private Button button2;

	private Button button3;

	private TrackBar trackBar1;

	private PictureBox pictureBox3;

	private TextBox textBox7;

	public Form1()
	{
		InitializeComponent();
		LoadPlcIp();
		// Single-window look: no native title bar/border — the web UI is the whole app.
		FormBorderStyle = FormBorderStyle.None;
		MinimumSize = new Size(920, 580);
		Size = new Size(1280, 780);
		MaximizedBounds = Screen.PrimaryScreen.WorkingArea;
		StartPosition = FormStartPosition.CenterScreen;
		WindowState = FormWindowState.Maximized;
		// Hide the legacy DevExpress controls so they never flash before the web UI loads.
		BackColor = Color.FromArgb(10, 18, 30);
		foreach (Control c in Controls)
		{
			c.Visible = false;
		}
		autoTimer = new Timer { Interval = 3000 };
		autoTimer.Tick += AutoTimer_Tick;
		ApplyBrandIcon();
		InitWebUI();
	}

	private static string IpConfigPath => Path.Combine(Application.StartupPath, "plc-ip.txt");

	private void LoadPlcIp()
	{
		try
		{
			if (File.Exists(IpConfigPath))
			{
				string s = File.ReadAllText(IpConfigPath).Trim();
				if (!string.IsNullOrEmpty(s))
				{
					plcIp = s;
				}
			}
		}
		catch
		{
		}
	}

	private void AutoTimer_Tick(object sender, EventArgs e)
	{
		if (!autoConnect)
		{
			return;
		}
		if (plc == null || !plc.IsConnected)
		{
			silentConnect = true;
			try
			{
				btnConnection_click_Click(btnConnection_click, EventArgs.Empty);
			}
			finally
			{
				silentConnect = false;
			}
		}
	}

	// Enable edge/corner resizing on the borderless window (when restored).
	protected override void WndProc(ref Message m)
	{
		const int WM_NCHITTEST = 132;
		const int HTCLIENT = 1;
		const int grip = 7;
		if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
		{
			base.WndProc(ref m);
			if ((int)m.Result == HTCLIENT)
			{
				int lp = m.LParam.ToInt32();
				Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
				int w = ClientSize.Width;
				int h = ClientSize.Height;
				bool left = p.X <= grip;
				bool right = p.X >= w - grip;
				bool top = p.Y <= grip;
				bool bottom = p.Y >= h - grip;
				if (top && left)
				{
					m.Result = (IntPtr)13;
				}
				else if (top && right)
				{
					m.Result = (IntPtr)14;
				}
				else if (bottom && left)
				{
					m.Result = (IntPtr)16;
				}
				else if (bottom && right)
				{
					m.Result = (IntPtr)17;
				}
				else if (left)
				{
					m.Result = (IntPtr)10;
				}
				else if (right)
				{
					m.Result = (IntPtr)11;
				}
				else if (top)
				{
					m.Result = (IntPtr)12;
				}
				else if (bottom)
				{
					m.Result = (IntPtr)15;
				}
			}
			return;
		}
		base.WndProc(ref m);
	}

	// Use the project's own favicon as the window/taskbar icon.
	private void ApplyBrandIcon()
	{
		try
		{
			using Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("favicon.ico");
			if (s != null)
			{
				Icon = new Icon(s);
			}
		}
		catch
		{
		}
	}

	// ---- Web (WebView2) skin: fills the window, feeds off the same PLC data ----
	private async void InitWebUI()
	{
		try
		{
			webView = new WebView2
			{
				Dock = DockStyle.Fill,
				DefaultBackgroundColor = Color.FromArgb(10, 18, 30)
			};
			Controls.Add(webView);
			webView.Visible = true;
			webView.BringToFront();

			string userData = Path.Combine(Path.GetTempPath(), "AquaTestWebView2");
			CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userData);
			await webView.EnsureCoreWebView2Async(env);
			webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
			webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
			webView.CoreWebView2.WebMessageReceived += OnWebMessage;
			webView.CoreWebView2.NavigationCompleted += delegate
			{
				webReady = true;
				SendPrinters();
			};
			webView.CoreWebView2.NavigateToString(LoadHtml());
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "Arayüz başlatılamadı (WebView2 Runtime yüklü mü?).\n\n" + ex.Message, "AquaTest", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	private static string LoadHtml()
	{
		using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("aquatest.html");
		if (stream == null)
		{
			return "<h2 style='font-family:sans-serif'>aquatest.html gömülü kaynağı bulunamadı.</h2>";
		}
		using StreamReader reader = new StreamReader(stream);
		return InlineAssets(reader.ReadToEnd());
	}

	// The page stays a single document: {{asset:name}} placeholders are replaced with
	// data URIs built from the embedded logo and font files (AquaTest/assets).
	private static string InlineAssets(string html)
	{
		Assembly asm = Assembly.GetExecutingAssembly();
		foreach (string name in new[] { "crest.png", "michroma-400.woff2", "rajdhani-600.woff2", "rajdhani-700.woff2" })
		{
			using Stream asset = asm.GetManifestResourceStream("assets/" + name);
			if (asset == null)
			{
				continue;
			}
			using MemoryStream buffer = new MemoryStream();
			asset.CopyTo(buffer);
			string mime = name.EndsWith(".png", StringComparison.Ordinal) ? "image/png" : "font/woff2";
			html = html.Replace("{{asset:" + name + "}}", "data:" + mime + ";base64," + Convert.ToBase64String(buffer.ToArray()));
		}
		return html;
	}

	private static string Inv(double v)
	{
		return v.ToString("0.###", CultureInfo.InvariantCulture);
	}

	// Push the latest PLC values to the web UI (called from timer2_Tick).
	private void PushToWeb()
	{
		if (!webReady || webView?.CoreWebView2 == null)
		{
			return;
		}
		string json = "{\"type\":\"data\"," +
			"\"debi\":" + Inv(a) + "," +
			"\"basinc\":" + Inv(b) + "," +
			"\"toplam\":" + Inv(c) + "," +
			"\"durum\":" + Inv(ef) + "," +
			"\"debiMax\":" + Inv(el / 1000.0) + "," +
			"\"basincMax\":" + Inv(em / 10.0) + "," +
			"\"bosaltma\":" + Inv(ej / 1000.0) + "," +
			"\"doldurma\":" + Inv(ek / 1000.0) + "," +
			"\"olcuyor\":" + (timer1.Enabled ? "true" : "false") + "}";
		webView.CoreWebView2.PostWebMessageAsJson(json);
	}

	private static string JsonEsc(string s)
	{
		if (s == null)
		{
			return "";
		}
		return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
	}

	// Send the installed-printer list (and the current default) to the web UI.
	private void SendPrinters()
	{
		if (webView?.CoreWebView2 == null)
		{
			return;
		}
		try
		{
			StringBuilder sb = new StringBuilder();
			sb.Append("{\"type\":\"printers\",\"list\":[");
			bool first = true;
			foreach (string p in PrinterSettings.InstalledPrinters)
			{
				if (!first)
				{
					sb.Append(',');
				}
				first = false;
				sb.Append('"').Append(JsonEsc(p)).Append('"');
			}
			string cur = (listBox1.SelectedItem != null) ? listBox1.SelectedItem.ToString() : new PrinterSettings().PrinterName;
			sb.Append("],\"sel\":\"").Append(JsonEsc(cur)).Append("\"}");
			webView.CoreWebView2.PostWebMessageAsJson(sb.ToString());
		}
		catch
		{
		}
	}

	// Handle button commands coming from the web UI.
	private void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
	{
		string msg;
		try
		{
			msg = e.TryGetWebMessageAsString();
		}
		catch
		{
			return;
		}
		if (string.IsNullOrEmpty(msg))
		{
			return;
		}
		if (msg == "connect")
		{
			btnConnection_click_Click(btnConnection_click, EventArgs.Empty);
		}
		else if (msg == "disconnect")
		{
			btnDisconnection_Click(btnDisconnection, EventArgs.Empty);
			webView.CoreWebView2.PostWebMessageAsJson("{\"type\":\"disconnected\"}");
		}
		else if (msg == "start" || msg == "stop")
		{
			button2_Click_2(button2, EventArgs.Empty);
		}
		else if (msg.StartsWith("send:"))
		{
			string[] parts = msg.Substring(5).Split(',');
			if (parts.Length >= 3)
			{
				textBox5.Text = parts[0].Trim();
				textBox6.Text = parts[1].Trim();
				textBox7.Text = parts[2].Trim();
				button4_Click_1(button2, EventArgs.Empty);
			}
		}
		else if (msg.StartsWith("setprinter:"))
		{
			string name = msg.Substring("setprinter:".Length);
			int idx = listBox1.FindStringExact(name);
			if (idx >= 0)
			{
				listBox1.SelectedIndex = idx;
			}
			else
			{
				listBox1.Items.Add(name);
				listBox1.SelectedIndex = listBox1.Items.Count - 1;
			}
		}
		else if (msg == "print")
		{
			if (plc == null || !plc.IsConnected)
			{
				MessageBox.Show(this, "Yazdırmadan önce PLC'ye bağlanın.", "AquaTest", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}
			if (listBox1.SelectedIndex < 0)
			{
				MessageBox.Show(this, "Lütfen üst çubuktan bir yazıcı seçin.", "AquaTest", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}
			try
			{
				button1_Click(button1, EventArgs.Empty);
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "Yazdırma hatası: " + ex.Message, "AquaTest", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}
		else if (msg == "win:min")
		{
			WindowState = FormWindowState.Minimized;
		}
		else if (msg == "win:max")
		{
			WindowState = (WindowState == FormWindowState.Maximized) ? FormWindowState.Normal : FormWindowState.Maximized;
		}
		else if (msg == "win:close")
		{
			Close();
		}
		else if (msg == "drag")
		{
			// Let the user drag the borderless window by the web title bar.
			ReleaseCapture();
			SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
		}
		else if (msg == "ayarlar")
		{
			OpenSettings();
		}
		else if (msg == "olcumler")
		{
			OpenMeasurements();
		}
		else if (msg.StartsWith("oto:"))
		{
			autoConnect = (msg == "oto:on");
			autoTimer.Enabled = autoConnect;
		}
	}

	// Ayarlar: change the PLC IP address (saved next to the exe, used on connect).
	private void OpenSettings()
	{
		string entered = Microsoft.VisualBasic.Interaction.InputBox("PLC IP adresi:", "AquaTest — Ayarlar", plcIp);
		if (!string.IsNullOrWhiteSpace(entered))
		{
			plcIp = entered.Trim();
			try
			{
				File.WriteAllText(IpConfigPath, plcIp);
			}
			catch
			{
			}
		}
	}

	// Ölçümler: open (creating if needed) the measurements folder.
	private void OpenMeasurements()
	{
		try
		{
			string dir = Path.Combine(Application.StartupPath, "Olcumler");
			Directory.CreateDirectory(dir);
			Process.Start("explorer.exe", dir);
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "Klasör açılamadı: " + ex.Message, "AquaTest", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	public static string CPUSeriNoCek()
	{
		string result = "";
		ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("Select * FROM WIN32_Processor");
		ManagementObjectCollection managementObjectCollection = managementObjectSearcher.Get();
		foreach (ManagementObject item in managementObjectCollection)
		{
			result = item["ProcessorId"].ToString();
		}
		return result;
	}

	public static string getHddSerial()
	{
		string result = null;
		ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("Select * FROM WIN32_DiskDrive");
		ManagementObjectCollection managementObjectCollection = managementObjectSearcher.Get();
		foreach (ManagementObject item in managementObjectCollection)
		{
			result = (string)item["SerialNumber"];
		}
		return result;
	}

	private void SetEnabledBotton(bool flag)
	{
		btnConnection_click.Enabled = flag;
		btnDisconnection.Enabled = !btnConnection_click.Enabled;
	}

	private void listAllPrinters()
	{
		foreach (object installedPrinter in PrinterSettings.InstalledPrinters)
		{
			listBox1.Items.Add(installedPrinter.ToString());
		}
	}

	private void chart1_Click(object sender, EventArgs e)
	{
	}

	private void chart1_Click_2(object sender, EventArgs e)
	{
	}

	private void chart1_Click_1(object sender, EventArgs e)
	{
	}

	private void button3_Click(object sender, EventArgs e)
	{
		plc.Write("MW400", 0);
		if (timer1.Enabled)
		{
			timer1.Enabled = false;
			timer3.Enabled = false;
			button3.Enabled = false;
			d = 0;
		}
		else
		{
			button3.Enabled = true;
			timer1.Enabled = true;
			timer3.Enabled = true;
		}
	}

	private void trackBar1_Scroll(object sender, EventArgs e)
	{
	}

	private void Form1_Load(object sender, EventArgs e)
	{
		chart1.Width = statusStrip1.Size.Width - 20;
		chart2.Width = statusStrip1.Size.Width - 20;
		chart3.Width = statusStrip1.Size.Width - 20;
		pictureBox4.Width = 1380;
		pictureBox4.Height = 700;
		if (i < 1.0)
		{
			btnConnection_click_Click(btnDisconnection, new EventArgs());
		}
		listAllPrinters();
		_ = Settings.Default.listboxayar;
		if (true)
		{
			listBox1.SelectedIndex = Settings.Default.listboxayar;
		}
		checkBox1.Checked = Settings.Default.check1;
		checkBox2.Checked = Settings.Default.check2;
		checkBox3.Checked = Settings.Default.check3;
	}

	private void timer1_Tick(object sender, EventArgs e)
	{
		List<DateTime> list = new List<DateTime>();
		DateTime now = DateTime.Now;
		list.Add(now);
		if (a < 65500.0 && checkBox1.Checked)
		{
			chart1.Series[0].Name = now.ToString("dd.MM.yyyy") + " Max:" + Convert.ToDouble(el) / 1000.0 + " -Debi / Flowrate(Lt/s)";
			chart1.Series[0].Points.AddXY(now.ToString("HH:mm:ss:ff"), a);
		}
		if (b < 65500.0 && checkBox2.Checked)
		{
			chart2.Series[0].Name = now.ToString("dd.MM.yyyy") + " Max:" + Convert.ToDouble(em) / 10.0 + " -Su Basıncı / Water Pressure(Bar)";
			chart2.Series[0].Points.AddXY(now.ToString("HH:mm:ss:ff"), b);
		}
		if (c < 65500.0 && checkBox3.Checked)
		{
			chart3.Series[0].Name = now.ToString("dd.MM.yyyy") + " Boşaltma:" + ej / 1000.0 + "s Doldurma:" + ek / 1000.0 + "s / Flushing,Filling Time(s)";
			chart3.Series[0].Points.AddXY(now.ToString("HH:mm:ss:ff"), c);
		}
	}

	private void button1_Click(object sender, EventArgs e)
	{
		plc.Write("MW400", 0);
		MyPrintDocument.DefaultPageSettings.PrinterSettings.PrinterName = listBox1.SelectedItem.ToString();
		chart1.Width = 10000;
		chart1.Height = 6500;
		chart1.Printing.PrintDocument.DefaultPageSettings.Landscape = true;
		chart1.Printing.PrintDocument.Print();
		chart2.Width = 10000;
		chart2.Height = 6500;
		chart2.Printing.PrintDocument.DefaultPageSettings.Landscape = true;
		chart2.Printing.PrintDocument.Print();
		chart3.Width = 10000;
		chart3.Height = 6500;
		chart3.Printing.PrintDocument.DefaultPageSettings.Landscape = true;
		chart3.Printing.PrintDocument.Print();
		chart1.Width = statusStrip1.Size.Width - 20;
		chart2.Width = statusStrip1.Size.Width - 20;
		chart3.Width = statusStrip1.Size.Width - 20;
		chart1.Height = 186;
		chart2.Height = 186;
		chart3.Height = 186;
		MyPrintDocument.Dispose();
	}

	private void listBox1_SelectedIndexChanged(object sender, EventArgs e)
	{
		string defaultPrinter = listBox1.SelectedItem.ToString();
		myPrinters.SetDefaultPrinter(defaultPrinter);
	}

	private void programi_Sil()
	{
		Process process = new Process();
		ProcessStartInfo processStartInfo = new ProcessStartInfo("cmd.exe", "/C del \"" + Application.ExecutablePath + "\"");
		processStartInfo.CreateNoWindow = true;
		processStartInfo.UseShellExecute = false;
		process = Process.Start(processStartInfo);
		process.Close();
	}

	private void programi_sil2()
	{
		Process.Start(new ProcessStartInfo
		{
			Arguments = "/C del \"" + Application.ExecutablePath + "\"",
			WindowStyle = ProcessWindowStyle.Hidden,
			CreateNoWindow = true,
			FileName = "cmd.exe"
		});
	}

	private void Form1_FormClosing(object sender, FormClosingEventArgs e)
	{
		btnDisconnection_Click(btnDisconnection, new EventArgs());
		Settings.Default.check1 = false;
		Settings.Default.check2 = false;
		Settings.Default.check3 = false;
		Settings.Default.check1 = checkBox1.Checked;
		Settings.Default.check2 = checkBox2.Checked;
		Settings.Default.check3 = checkBox3.Checked;
		Settings.Default.listboxayar = 0;
		foreach (object item in listBox1.Items)
		{
			Settings.Default.listboxayar = listBox1.SelectedIndex;
		}
		Settings.Default.Save();
	}

	private void timer2_Tick(object sender, EventArgs e)
	{
		a = Convert.ToDouble(plc.Read("MW100"));
		b = Convert.ToDouble(plc.Read("MW200")) / 10.0;
		c = Convert.ToDouble(plc.Read("MW300"));
		ef = Convert.ToDouble(plc.Read("MW400"));
		eg = Convert.ToDouble(plc.Read("MW402"));
		eh = Convert.ToDouble(plc.Read("MW404"));
		ei = Convert.ToDouble(plc.Read("MW406"));
		ej = Convert.ToDouble(plc.Read("MD1004"));
		ek = Convert.ToDouble(plc.Read("MD1018"));
		el = Convert.ToDouble(plc.Read("MW420"));
		em = Convert.ToDouble(plc.Read("MW422"));
		textBox1.Text = a.ToString();
		textBox2.Text = b.ToString();
		textBox3.Text = c.ToString();
		textBox4.Text = ef.ToString();
		if (ef == 1.0 && !timer1.Enabled)
		{
			button2_Click_2(button2, new EventArgs());
			button2.Text = "Ölçüm Durdur";
		}
		if (ef == 0.0 && timer1.Enabled)
		{
			button3_Click(button2, new EventArgs());
			button2.Text = "Ölçüm Başlat";
			DataPoint dataPoint = chart1.Series[0].Points.FindMaxByValue();
			dataPoint.MarkerStyle = MarkerStyle.Circle;
			dataPoint.MarkerSize = 10;
			DataPoint dataPoint2 = chart1.Series[0].Points.FindMaxByValue();
			dataPoint.Label = "Max (bar)= " + dataPoint2.YValues[0].ToString("F1");
			dataPoint.LabelForeColor = Color.Black;
			dataPoint.LabelBackColor = Color.White;
			dataPoint.LabelBorderColor = Color.Black;
		}
		if (ef == 2.0 && timer1.Enabled)
		{
			button1_Click(button1, new EventArgs());
			button2.Text = "Ölçüm Başlat";
		}
		if (eg == 1.0)
		{
			checkBox1.Checked = true;
		}
		else
		{
			checkBox1.Checked = false;
		}
		if (eh == 1.0)
		{
			checkBox2.Checked = true;
		}
		else
		{
			checkBox2.Checked = false;
		}
		if (ei == 1.0)
		{
			checkBox3.Checked = true;
		}
		else
		{
			checkBox3.Checked = false;
		}
		PushToWeb();
	}

	private void button4_Click(object sender, EventArgs e)
	{
	}

	private void btnConnection_click_Click(object sender, EventArgs e)
	{
		try
		{
			if (string.IsNullOrEmpty(plcIp))
			{
				throw new Exception("Lütfen Ayarlar'dan IP adresini girin");
			}
			int num = 3;
			string ip = plcIp;
			plc = new PLC(num switch
			{
				0 => CPU_Type.S7200, 
				1 => CPU_Type.S7300, 
				2 => CPU_Type.S7400, 
				3 => CPU_Type.S71200, 
				_ => CPU_Type.S71200, 
			}, ip, 0, 1);
			if (!plc.IsAvailable)
			{
				throw new Exception("Bağlanacak PLC bulunamadı!");
			}
			errCode = plc.Open();
			if (errCode != ExceptionCode.ExceptionNo)
			{
				throw new Exception(plc.lastErrorString);
			}
			timer2.Enabled = true;
			SetEnabledBotton(flag: false);
			pictureBox2.Visible = false;
			plc.Write("MW400", 0);
			textBox5.Text = plc.Read("MW414").ToString();
			textBox6.Text = plc.Read("MW416").ToString();
		}
		catch (Exception ex)
		{
			timer2.Enabled = false;
			pictureBox2.Visible = true;
			if (!silentConnect)
			{
				MessageBox.Show(this, ex.Message, "Bildiri", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			}
		}
	}

	private void Form1_Resize(object sender, EventArgs e)
	{
	}

	private void statusStrip1_Resize(object sender, EventArgs e)
	{
		chart1.Width = statusStrip1.Size.Width - 20;
		chart2.Width = statusStrip1.Size.Width - 20;
		chart3.Width = statusStrip1.Size.Width - 20;
	}

	private void trackBar1_Scroll_1(object sender, EventArgs e)
	{
		timer1.Interval = trackBar1.Value;
	}

	private void timer3_Tick(object sender, EventArgs e)
	{
		if (d < 400)
		{
			d++;
			toolStripProgressBar1.Value = d;
		}
		else
		{
			button2_Click_2(button2, new EventArgs());
			plc.Write("MW400", 0);
			MessageBox.Show("Ölçüm Zaman Aşımına Uğradı");
		}
	}

	private void pictureBox1_Click(object sender, EventArgs e)
	{
	}

	private void pictureBox2_Click(object sender, EventArgs e)
	{
	}

	private void comboBox1_SelectedIndexChanged(object sender, EventArgs e)
	{
	}

	private void textBox1_TextChanged(object sender, EventArgs e)
	{
	}

	private void Form1_FormClosed(object sender, FormClosedEventArgs e)
	{
	}

	private void label7_Click(object sender, EventArgs e)
	{
	}

	private void button4_Click_1(object sender, EventArgs e)
	{
		plc.Write("MW414", Convert.ToInt32(textBox5.Text));
		plc.Write("MW416", Convert.ToInt32(textBox6.Text));
		double num = Convert.ToDouble(textBox7.Text);
		if (num == 0.0 || num > 10.0)
		{
			MessageBox.Show("Geçersiz Bar Değeri");
		}
		else
		{
			plc.Write("MW424", Convert.ToInt32(num * 10.0));
		}
	}

	private void chart1_Click_3(object sender, EventArgs e)
	{
	}

	private void chart3_DoubleClick(object sender, EventArgs e)
	{
	}

	private void chart2_DoubleClick(object sender, EventArgs e)
	{
	}

	private void chart1_DoubleClick(object sender, EventArgs e)
	{
	}

	private void timer4_Tick(object sender, EventArgs e)
	{
		Random random = new Random();
		if (d < 150)
		{
			d += random.Next(50);
			label5.Text = "Yükleniyor..." + d;
			if (d > 100)
			{
				progressBar1.Value = 100;
				pictureBox4.Visible = false;
				progressBar1.Visible = false;
				label5.Visible = false;
				d = 0;
			}
			else
			{
				progressBar1.Value = d;
			}
		}
	}

	private void btnDisconnection_Click(object sender, EventArgs e)
	{
		try
		{
			SetEnabledBotton(flag: true);
			timer2.Enabled = false;
			timer1.Enabled = false;
			timer3.Enabled = false;
			pictureBox2.Visible = false;
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, ex.Message, "Bildiri", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
	}

	private void button2_Click_1(object sender, EventArgs e)
	{
	}

	private void button2_Click_2(object sender, EventArgs e)
	{
		chart1.Series[0].Points.Clear();
		chart2.Series[0].Points.Clear();
		chart3.Series[0].Points.Clear();
		if (!label5.Visible)
		{
			timer4.Enabled = false;
		}
		plc.Write("MW400", 1);
		if (timer1.Enabled)
		{
			timer1.Enabled = false;
			timer3.Enabled = false;
			button3.Enabled = false;
			d = 0;
		}
		else
		{
			button3.Enabled = true;
			timer1.Enabled = true;
			timer3.Enabled = true;
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		this.components = new System.ComponentModel.Container();
		System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
		System.Windows.Forms.DataVisualization.Charting.Legend legend = new System.Windows.Forms.DataVisualization.Charting.Legend();
		System.Windows.Forms.DataVisualization.Charting.Series series = new System.Windows.Forms.DataVisualization.Charting.Series();
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(AquaTest.Form1));
		System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea2 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
		System.Windows.Forms.DataVisualization.Charting.Legend legend2 = new System.Windows.Forms.DataVisualization.Charting.Legend();
		System.Windows.Forms.DataVisualization.Charting.Series series2 = new System.Windows.Forms.DataVisualization.Charting.Series();
		System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea3 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
		System.Windows.Forms.DataVisualization.Charting.Legend legend3 = new System.Windows.Forms.DataVisualization.Charting.Legend();
		System.Windows.Forms.DataVisualization.Charting.Series series3 = new System.Windows.Forms.DataVisualization.Charting.Series();
		this.timer1 = new System.Windows.Forms.Timer(this.components);
		this.button1 = new System.Windows.Forms.Button();
		this.MyPrintDocument = new System.Drawing.Printing.PrintDocument();
		this.listBox1 = new System.Windows.Forms.ListBox();
		this.textBox1 = new System.Windows.Forms.TextBox();
		this.timer2 = new System.Windows.Forms.Timer(this.components);
		this.btnConnection_click = new System.Windows.Forms.Button();
		this.btnDisconnection = new System.Windows.Forms.Button();
		this.textBox2 = new System.Windows.Forms.TextBox();
		this.textBox3 = new System.Windows.Forms.TextBox();
		this.statusStrip1 = new System.Windows.Forms.StatusStrip();
		this.toolStripStatusLabel1 = new System.Windows.Forms.ToolStripStatusLabel();
		this.toolStripProgressBar1 = new System.Windows.Forms.ToolStripProgressBar();
		this.chart1 = new System.Windows.Forms.DataVisualization.Charting.Chart();
		this.label1 = new System.Windows.Forms.Label();
		this.label2 = new System.Windows.Forms.Label();
		this.label3 = new System.Windows.Forms.Label();
		this.label4 = new System.Windows.Forms.Label();
		this.timer3 = new System.Windows.Forms.Timer(this.components);
		this.pictureBox1 = new System.Windows.Forms.PictureBox();
		this.pictureBox4 = new System.Windows.Forms.PictureBox();
		this.progressBar1 = new System.Windows.Forms.ProgressBar();
		this.timer4 = new System.Windows.Forms.Timer(this.components);
		this.label5 = new System.Windows.Forms.Label();
		this.textBox4 = new System.Windows.Forms.TextBox();
		this.label6 = new System.Windows.Forms.Label();
		this.chart2 = new System.Windows.Forms.DataVisualization.Charting.Chart();
		this.chart3 = new System.Windows.Forms.DataVisualization.Charting.Chart();
		this.checkBox1 = new System.Windows.Forms.CheckBox();
		this.checkBox2 = new System.Windows.Forms.CheckBox();
		this.checkBox3 = new System.Windows.Forms.CheckBox();
		this.panel1 = new System.Windows.Forms.Panel();
		this.button2 = new System.Windows.Forms.Button();
		this.button3 = new System.Windows.Forms.Button();
		this.trackBar1 = new System.Windows.Forms.TrackBar();
		this.pictureBox3 = new System.Windows.Forms.PictureBox();
		this.panel2 = new System.Windows.Forms.Panel();
		this.panel3 = new System.Windows.Forms.Panel();
		this.pictureBox2 = new System.Windows.Forms.PictureBox();
		this.panel4 = new System.Windows.Forms.Panel();
		this.label9 = new System.Windows.Forms.Label();
		this.button4 = new System.Windows.Forms.Button();
		this.label8 = new System.Windows.Forms.Label();
		this.label7 = new System.Windows.Forms.Label();
		this.textBox6 = new System.Windows.Forms.TextBox();
		this.textBox5 = new System.Windows.Forms.TextBox();
		this.textBox7 = new System.Windows.Forms.TextBox();
		this.statusStrip1.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.chart1).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.pictureBox1).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.pictureBox4).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.chart2).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.chart3).BeginInit();
		this.panel1.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.trackBar1).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.pictureBox3).BeginInit();
		this.panel2.SuspendLayout();
		this.panel3.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.pictureBox2).BeginInit();
		this.panel4.SuspendLayout();
		base.SuspendLayout();
		this.timer1.Interval = 10;
		this.timer1.Tick += new System.EventHandler(timer1_Tick);
		this.button1.Location = new System.Drawing.Point(316, 81);
		this.button1.Name = "button1";
		this.button1.Size = new System.Drawing.Size(115, 31);
		this.button1.TabIndex = 4;
		this.button1.Text = "Yazdır";
		this.button1.UseVisualStyleBackColor = true;
		this.button1.Click += new System.EventHandler(button1_Click);
		this.listBox1.FormattingEnabled = true;
		this.listBox1.Location = new System.Drawing.Point(3, 4);
		this.listBox1.Name = "listBox1";
		this.listBox1.Size = new System.Drawing.Size(308, 108);
		this.listBox1.TabIndex = 5;
		this.listBox1.SelectedIndexChanged += new System.EventHandler(listBox1_SelectedIndexChanged);
		this.textBox1.Location = new System.Drawing.Point(4, 3);
		this.textBox1.Name = "textBox1";
		this.textBox1.Size = new System.Drawing.Size(116, 20);
		this.textBox1.TabIndex = 7;
		this.textBox1.TextChanged += new System.EventHandler(textBox1_TextChanged);
		this.timer2.Tick += new System.EventHandler(timer2_Tick);
		this.btnConnection_click.Location = new System.Drawing.Point(316, 3);
		this.btnConnection_click.Name = "btnConnection_click";
		this.btnConnection_click.Size = new System.Drawing.Size(115, 31);
		this.btnConnection_click.TabIndex = 10;
		this.btnConnection_click.Text = "Bağlan";
		this.btnConnection_click.UseVisualStyleBackColor = true;
		this.btnConnection_click.Click += new System.EventHandler(btnConnection_click_Click);
		this.btnDisconnection.Location = new System.Drawing.Point(316, 42);
		this.btnDisconnection.Name = "btnDisconnection";
		this.btnDisconnection.Size = new System.Drawing.Size(115, 33);
		this.btnDisconnection.TabIndex = 11;
		this.btnDisconnection.Text = "Bağlantıyı Kes";
		this.btnDisconnection.UseVisualStyleBackColor = true;
		this.btnDisconnection.Click += new System.EventHandler(btnDisconnection_Click);
		this.textBox2.Location = new System.Drawing.Point(4, 33);
		this.textBox2.Name = "textBox2";
		this.textBox2.Size = new System.Drawing.Size(116, 20);
		this.textBox2.TabIndex = 16;
		this.textBox3.Location = new System.Drawing.Point(4, 63);
		this.textBox3.Name = "textBox3";
		this.textBox3.Size = new System.Drawing.Size(116, 20);
		this.textBox3.TabIndex = 17;
		this.statusStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[2] { this.toolStripStatusLabel1, this.toolStripProgressBar1 });
		this.statusStrip1.Location = new System.Drawing.Point(0, 708);
		this.statusStrip1.Name = "statusStrip1";
		this.statusStrip1.Size = new System.Drawing.Size(1402, 22);
		this.statusStrip1.TabIndex = 18;
		this.statusStrip1.Text = "statusStrip1";
		this.statusStrip1.Resize += new System.EventHandler(statusStrip1_Resize);
		this.toolStripStatusLabel1.Name = "toolStripStatusLabel1";
		this.toolStripStatusLabel1.Size = new System.Drawing.Size(116, 17);
		this.toolStripStatusLabel1.Text = "Ölçüm Zaman Aşımı";
		this.toolStripProgressBar1.Maximum = 400;
		this.toolStripProgressBar1.Name = "toolStripProgressBar1";
		this.toolStripProgressBar1.Size = new System.Drawing.Size(250, 16);
		this.toolStripProgressBar1.ToolTipText = "Timeout";
		this.chart1.BackColor = System.Drawing.Color.Silver;
		this.chart1.BackGradientStyle = System.Windows.Forms.DataVisualization.Charting.GradientStyle.HorizontalCenter;
		this.chart1.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
		this.chart1.BackImageTransparentColor = System.Drawing.Color.White;
		this.chart1.BackSecondaryColor = System.Drawing.Color.White;
		this.chart1.BorderlineColor = System.Drawing.Color.Transparent;
		this.chart1.BorderlineDashStyle = System.Windows.Forms.DataVisualization.Charting.ChartDashStyle.Dash;
		this.chart1.BorderlineWidth = 0;
		this.chart1.BorderSkin.BackImageTransparentColor = System.Drawing.Color.Red;
		this.chart1.BorderSkin.BackSecondaryColor = System.Drawing.Color.FromArgb(255, 128, 0);
		this.chart1.BorderSkin.BorderColor = System.Drawing.Color.Gray;
		chartArea.AxisY.LabelAutoFitMinFontSize = 5;
		chartArea.AxisY.MajorGrid.LineColor = System.Drawing.Color.LightGray;
		chartArea.AxisY.MaximumAutoSize = 10f;
		chartArea.BorderColor = System.Drawing.Color.Transparent;
		chartArea.InnerPlotPosition.Auto = false;
		chartArea.InnerPlotPosition.Height = 87f;
		chartArea.InnerPlotPosition.Width = 99f;
		chartArea.InnerPlotPosition.X = 1f;
		chartArea.InnerPlotPosition.Y = 13f;
		chartArea.Name = "ChartArea1";
		chartArea.Position.Auto = false;
		chartArea.Position.Height = 99f;
		chartArea.Position.Width = 99f;
		chartArea.Position.X = 1f;
		chartArea.ShadowColor = System.Drawing.Color.FromArgb(224, 224, 224);
		this.chart1.ChartAreas.Add(chartArea);
		this.chart1.ImeMode = System.Windows.Forms.ImeMode.Hiragana;
		legend.Name = "Legend1";
		this.chart1.Legends.Add(legend);
		this.chart1.Location = new System.Drawing.Point(3, 132);
		this.chart1.Name = "chart1";
		this.chart1.Palette = System.Windows.Forms.DataVisualization.Charting.ChartColorPalette.EarthTones;
		series.BackImageWrapMode = System.Windows.Forms.DataVisualization.Charting.ChartImageWrapMode.Scaled;
		series.BackSecondaryColor = System.Drawing.Color.White;
		series.BorderColor = System.Drawing.Color.White;
		series.BorderWidth = 3;
		series.ChartArea = "ChartArea1";
		series.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.Spline;
		series.Color = System.Drawing.Color.FromArgb(192, 0, 0);
		series.EmptyPointStyle.LabelForeColor = System.Drawing.Color.Bisque;
		series.Legend = "Legend1";
		series.MarkerSize = 1;
		series.Name = "Series1";
		series.ShadowColor = System.Drawing.Color.Black;
		series.SmartLabelStyle.CalloutLineColor = System.Drawing.Color.Silver;
		series.XAxisType = System.Windows.Forms.DataVisualization.Charting.AxisType.Secondary;
		series.XValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.Double;
		series.YValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.Double;
		this.chart1.Series.Add(series);
		this.chart1.Size = new System.Drawing.Size(1394, 186);
		this.chart1.TabIndex = 12;
		this.chart1.Click += new System.EventHandler(chart1_Click_3);
		this.chart1.DoubleClick += new System.EventHandler(chart1_DoubleClick);
		this.label1.AutoSize = true;
		this.label1.Location = new System.Drawing.Point(126, 15);
		this.label1.Name = "label1";
		this.label1.Size = new System.Drawing.Size(45, 13);
		this.label1.TabIndex = 19;
		this.label1.Text = "MW100";
		this.label2.AutoSize = true;
		this.label2.Location = new System.Drawing.Point(126, 41);
		this.label2.Name = "label2";
		this.label2.Size = new System.Drawing.Size(45, 13);
		this.label2.TabIndex = 20;
		this.label2.Text = "MW200";
		this.label3.AutoSize = true;
		this.label3.Location = new System.Drawing.Point(126, 67);
		this.label3.Name = "label3";
		this.label3.Size = new System.Drawing.Size(45, 13);
		this.label3.TabIndex = 21;
		this.label3.Text = "MW300";
		this.label4.AutoSize = true;
		this.label4.Location = new System.Drawing.Point(8, 88);
		this.label4.Name = "label4";
		this.label4.Size = new System.Drawing.Size(67, 13);
		this.label4.TabIndex = 23;
		this.label4.Text = "Ölçüm Sıklığı";
		this.timer3.Interval = 1000;
		this.timer3.Tick += new System.EventHandler(timer3_Tick);
		this.pictureBox1.BackgroundImage = (System.Drawing.Image)resources.GetObject("pictureBox1.BackgroundImage");
		this.pictureBox1.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Zoom;
		this.pictureBox1.Location = new System.Drawing.Point(28, 26);
		this.pictureBox1.Name = "pictureBox1";
		this.pictureBox1.Size = new System.Drawing.Size(100, 81);
		this.pictureBox1.TabIndex = 24;
		this.pictureBox1.TabStop = false;
		this.pictureBox1.Click += new System.EventHandler(pictureBox1_Click);
		this.pictureBox4.BackColor = System.Drawing.SystemColors.ActiveCaption;
		this.pictureBox4.BackgroundImage = (System.Drawing.Image)resources.GetObject("pictureBox4.BackgroundImage");
		this.pictureBox4.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Center;
		this.pictureBox4.Location = new System.Drawing.Point(0, 7);
		this.pictureBox4.Name = "pictureBox4";
		this.pictureBox4.Size = new System.Drawing.Size(22, 44);
		this.pictureBox4.TabIndex = 49;
		this.pictureBox4.TabStop = false;
		this.progressBar1.Location = new System.Drawing.Point(534, 461);
		this.progressBar1.Name = "progressBar1";
		this.progressBar1.Size = new System.Drawing.Size(307, 23);
		this.progressBar1.TabIndex = 50;
		this.timer4.Enabled = true;
		this.timer4.Interval = 500;
		this.timer4.Tick += new System.EventHandler(timer4_Tick);
		this.label5.AutoSize = true;
		this.label5.BackColor = System.Drawing.Color.White;
		this.label5.Font = new System.Drawing.Font("Microsoft Sans Serif", 15.75f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, 162);
		this.label5.Location = new System.Drawing.Point(615, 433);
		this.label5.Name = "label5";
		this.label5.Size = new System.Drawing.Size(145, 25);
		this.label5.TabIndex = 51;
		this.label5.Text = "Yükleniyor...";
		this.textBox4.Location = new System.Drawing.Point(4, 91);
		this.textBox4.Name = "textBox4";
		this.textBox4.Size = new System.Drawing.Size(116, 20);
		this.textBox4.TabIndex = 7;
		this.label6.AutoSize = true;
		this.label6.Location = new System.Drawing.Point(126, 94);
		this.label6.Name = "label6";
		this.label6.Size = new System.Drawing.Size(45, 13);
		this.label6.TabIndex = 21;
		this.label6.Text = "MW400";
		this.chart2.BackColor = System.Drawing.Color.Silver;
		this.chart2.BackGradientStyle = System.Windows.Forms.DataVisualization.Charting.GradientStyle.HorizontalCenter;
		this.chart2.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
		this.chart2.BackImageTransparentColor = System.Drawing.Color.White;
		this.chart2.BackSecondaryColor = System.Drawing.Color.White;
		this.chart2.BorderlineColor = System.Drawing.Color.Transparent;
		this.chart2.BorderlineWidth = 0;
		this.chart2.BorderSkin.BackImageTransparentColor = System.Drawing.Color.Red;
		this.chart2.BorderSkin.BackSecondaryColor = System.Drawing.Color.FromArgb(255, 128, 0);
		this.chart2.BorderSkin.BorderColor = System.Drawing.Color.Gray;
		chartArea2.AxisY.LabelAutoFitMinFontSize = 5;
		chartArea2.AxisY.MajorGrid.LineColor = System.Drawing.Color.LightGray;
		chartArea2.AxisY.MaximumAutoSize = 10f;
		chartArea2.BorderColor = System.Drawing.Color.Transparent;
		chartArea2.InnerPlotPosition.Auto = false;
		chartArea2.InnerPlotPosition.Height = 87f;
		chartArea2.InnerPlotPosition.Width = 99f;
		chartArea2.InnerPlotPosition.X = 1f;
		chartArea2.InnerPlotPosition.Y = 13f;
		chartArea2.Name = "ChartArea1";
		chartArea2.Position.Auto = false;
		chartArea2.Position.Height = 99f;
		chartArea2.Position.Width = 99f;
		chartArea2.Position.X = 1f;
		chartArea2.ShadowColor = System.Drawing.Color.FromArgb(224, 224, 224);
		this.chart2.ChartAreas.Add(chartArea2);
		this.chart2.ImeMode = System.Windows.Forms.ImeMode.NoControl;
		legend2.Name = "Legend1";
		this.chart2.Legends.Add(legend2);
		this.chart2.Location = new System.Drawing.Point(3, 324);
		this.chart2.Name = "chart2";
		this.chart2.Palette = System.Windows.Forms.DataVisualization.Charting.ChartColorPalette.EarthTones;
		series2.BackImageWrapMode = System.Windows.Forms.DataVisualization.Charting.ChartImageWrapMode.Scaled;
		series2.BackSecondaryColor = System.Drawing.Color.White;
		series2.BorderColor = System.Drawing.Color.White;
		series2.BorderWidth = 3;
		series2.ChartArea = "ChartArea1";
		series2.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.Spline;
		series2.Color = System.Drawing.Color.Green;
		series2.EmptyPointStyle.LabelForeColor = System.Drawing.Color.Bisque;
		series2.LabelForeColor = System.Drawing.Color.Transparent;
		series2.Legend = "Legend1";
		series2.MarkerSize = 1;
		series2.Name = "Series1";
		series2.ShadowColor = System.Drawing.Color.LightGray;
		series2.SmartLabelStyle.CalloutLineColor = System.Drawing.Color.Silver;
		series2.XAxisType = System.Windows.Forms.DataVisualization.Charting.AxisType.Secondary;
		series2.XValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.Double;
		series2.YValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.Double;
		this.chart2.Series.Add(series2);
		this.chart2.Size = new System.Drawing.Size(1394, 186);
		this.chart2.TabIndex = 12;
		this.chart2.DoubleClick += new System.EventHandler(chart2_DoubleClick);
		this.chart3.BackColor = System.Drawing.Color.Silver;
		this.chart3.BackGradientStyle = System.Windows.Forms.DataVisualization.Charting.GradientStyle.HorizontalCenter;
		this.chart3.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
		this.chart3.BackImageTransparentColor = System.Drawing.Color.White;
		this.chart3.BackSecondaryColor = System.Drawing.Color.White;
		this.chart3.BorderlineColor = System.Drawing.Color.Transparent;
		this.chart3.BorderlineWidth = 0;
		this.chart3.BorderSkin.BackImageTransparentColor = System.Drawing.Color.Red;
		this.chart3.BorderSkin.BackSecondaryColor = System.Drawing.Color.FromArgb(255, 128, 0);
		this.chart3.BorderSkin.BorderColor = System.Drawing.Color.Gray;
		chartArea3.AxisY.LabelAutoFitMinFontSize = 5;
		chartArea3.AxisY.MajorGrid.LineColor = System.Drawing.Color.LightGray;
		chartArea3.AxisY.MaximumAutoSize = 10f;
		chartArea3.BorderColor = System.Drawing.Color.Transparent;
		chartArea3.InnerPlotPosition.Auto = false;
		chartArea3.InnerPlotPosition.Height = 87f;
		chartArea3.InnerPlotPosition.Width = 99f;
		chartArea3.InnerPlotPosition.X = 1f;
		chartArea3.InnerPlotPosition.Y = 13f;
		chartArea3.Name = "ChartArea1";
		chartArea3.Position.Auto = false;
		chartArea3.Position.Height = 99f;
		chartArea3.Position.Width = 99f;
		chartArea3.Position.X = 1f;
		chartArea3.ShadowColor = System.Drawing.Color.FromArgb(224, 224, 224);
		this.chart3.ChartAreas.Add(chartArea3);
		this.chart3.ImeMode = System.Windows.Forms.ImeMode.NoControl;
		legend3.Name = "Legend1";
		this.chart3.Legends.Add(legend3);
		this.chart3.Location = new System.Drawing.Point(3, 516);
		this.chart3.Name = "chart3";
		this.chart3.Palette = System.Windows.Forms.DataVisualization.Charting.ChartColorPalette.EarthTones;
		series3.BackImageWrapMode = System.Windows.Forms.DataVisualization.Charting.ChartImageWrapMode.Scaled;
		series3.BackSecondaryColor = System.Drawing.Color.White;
		series3.BorderColor = System.Drawing.Color.White;
		series3.BorderWidth = 3;
		series3.ChartArea = "ChartArea1";
		series3.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.Spline;
		series3.Color = System.Drawing.Color.FromArgb(0, 0, 192);
		series3.EmptyPointStyle.LabelForeColor = System.Drawing.Color.Bisque;
		series3.Legend = "Legend1";
		series3.MarkerSize = 1;
		series3.Name = "Series1";
		series3.ShadowColor = System.Drawing.Color.Black;
		series3.SmartLabelStyle.CalloutLineColor = System.Drawing.Color.Silver;
		series3.XAxisType = System.Windows.Forms.DataVisualization.Charting.AxisType.Secondary;
		series3.XValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.Double;
		series3.YValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.Double;
		this.chart3.Series.Add(series3);
		this.chart3.Size = new System.Drawing.Size(1394, 186);
		this.chart3.TabIndex = 12;
		this.chart3.DoubleClick += new System.EventHandler(chart3_DoubleClick);
		this.checkBox1.AutoSize = true;
		this.checkBox1.Checked = true;
		this.checkBox1.CheckState = System.Windows.Forms.CheckState.Checked;
		this.checkBox1.Location = new System.Drawing.Point(279, 8);
		this.checkBox1.Name = "checkBox1";
		this.checkBox1.Size = new System.Drawing.Size(63, 17);
		this.checkBox1.TabIndex = 52;
		this.checkBox1.Text = "Grafik 1";
		this.checkBox1.UseVisualStyleBackColor = true;
		this.checkBox2.AutoSize = true;
		this.checkBox2.Checked = true;
		this.checkBox2.CheckState = System.Windows.Forms.CheckState.Checked;
		this.checkBox2.Location = new System.Drawing.Point(279, 38);
		this.checkBox2.Name = "checkBox2";
		this.checkBox2.Size = new System.Drawing.Size(63, 17);
		this.checkBox2.TabIndex = 53;
		this.checkBox2.Text = "Grafik 2";
		this.checkBox2.UseVisualStyleBackColor = true;
		this.checkBox3.AutoSize = true;
		this.checkBox3.Checked = true;
		this.checkBox3.CheckState = System.Windows.Forms.CheckState.Checked;
		this.checkBox3.Location = new System.Drawing.Point(279, 67);
		this.checkBox3.Name = "checkBox3";
		this.checkBox3.Size = new System.Drawing.Size(63, 17);
		this.checkBox3.TabIndex = 54;
		this.checkBox3.Text = "Grafik 3";
		this.checkBox3.UseVisualStyleBackColor = true;
		this.panel1.BackColor = System.Drawing.SystemColors.Info;
		this.panel1.Controls.Add(this.button2);
		this.panel1.Controls.Add(this.button3);
		this.panel1.Controls.Add(this.trackBar1);
		this.panel1.Controls.Add(this.pictureBox3);
		this.panel1.Controls.Add(this.checkBox3);
		this.panel1.Controls.Add(this.checkBox2);
		this.panel1.Controls.Add(this.checkBox1);
		this.panel1.Controls.Add(this.label4);
		this.panel1.Location = new System.Drawing.Point(779, 11);
		this.panel1.Name = "panel1";
		this.panel1.Size = new System.Drawing.Size(352, 115);
		this.panel1.TabIndex = 55;
		this.button2.Location = new System.Drawing.Point(11, 8);
		this.button2.Name = "button2";
		this.button2.Size = new System.Drawing.Size(116, 31);
		this.button2.TabIndex = 67;
		this.button2.Text = "Ölçüm Başlat";
		this.button2.UseVisualStyleBackColor = true;
		this.button2.Click += new System.EventHandler(button2_Click_2);
		this.button3.Enabled = false;
		this.button3.Location = new System.Drawing.Point(133, 7);
		this.button3.Name = "button3";
		this.button3.Size = new System.Drawing.Size(116, 31);
		this.button3.TabIndex = 66;
		this.button3.Text = "Ölçüm Duraklat";
		this.button3.UseVisualStyleBackColor = true;
		this.button3.Click += new System.EventHandler(button3_Click);
		this.trackBar1.BackColor = System.Drawing.SystemColors.Info;
		this.trackBar1.Location = new System.Drawing.Point(72, 81);
		this.trackBar1.Maximum = 100;
		this.trackBar1.Minimum = 10;
		this.trackBar1.Name = "trackBar1";
		this.trackBar1.Size = new System.Drawing.Size(270, 45);
		this.trackBar1.TabIndex = 65;
		this.trackBar1.TickFrequency = 10;
		this.trackBar1.Value = 10;
		this.pictureBox3.BackgroundImage = (System.Drawing.Image)resources.GetObject("pictureBox3.BackgroundImage");
		this.pictureBox3.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Zoom;
		this.pictureBox3.Location = new System.Drawing.Point(99, 20);
		this.pictureBox3.Name = "pictureBox3";
		this.pictureBox3.Size = new System.Drawing.Size(140, 81);
		this.pictureBox3.TabIndex = 64;
		this.pictureBox3.TabStop = false;
		this.panel2.BackColor = System.Drawing.SystemColors.Menu;
		this.panel2.Controls.Add(this.label1);
		this.panel2.Controls.Add(this.label6);
		this.panel2.Controls.Add(this.label3);
		this.panel2.Controls.Add(this.label2);
		this.panel2.Controls.Add(this.textBox3);
		this.panel2.Controls.Add(this.textBox2);
		this.panel2.Controls.Add(this.textBox4);
		this.panel2.Controls.Add(this.textBox1);
		this.panel2.Location = new System.Drawing.Point(603, 11);
		this.panel2.Name = "panel2";
		this.panel2.Size = new System.Drawing.Size(173, 115);
		this.panel2.TabIndex = 56;
		this.panel3.BackColor = System.Drawing.SystemColors.ActiveCaption;
		this.panel3.Controls.Add(this.btnDisconnection);
		this.panel3.Controls.Add(this.btnConnection_click);
		this.panel3.Controls.Add(this.button1);
		this.panel3.Controls.Add(this.listBox1);
		this.panel3.Location = new System.Drawing.Point(168, 11);
		this.panel3.Name = "panel3";
		this.panel3.Size = new System.Drawing.Size(433, 115);
		this.panel3.TabIndex = 57;
		this.pictureBox2.BackgroundImage = (System.Drawing.Image)resources.GetObject("pictureBox2.BackgroundImage");
		this.pictureBox2.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Zoom;
		this.pictureBox2.Location = new System.Drawing.Point(28, 26);
		this.pictureBox2.Name = "pictureBox2";
		this.pictureBox2.Size = new System.Drawing.Size(100, 81);
		this.pictureBox2.TabIndex = 59;
		this.pictureBox2.TabStop = false;
		this.pictureBox2.Click += new System.EventHandler(pictureBox2_Click);
		this.panel4.BackColor = System.Drawing.SystemColors.ButtonFace;
		this.panel4.Controls.Add(this.textBox7);
		this.panel4.Controls.Add(this.label9);
		this.panel4.Controls.Add(this.button4);
		this.panel4.Controls.Add(this.label8);
		this.panel4.Controls.Add(this.label7);
		this.panel4.Controls.Add(this.textBox6);
		this.panel4.Controls.Add(this.textBox5);
		this.panel4.Location = new System.Drawing.Point(1137, 11);
		this.panel4.Name = "panel4";
		this.panel4.Size = new System.Drawing.Size(177, 115);
		this.panel4.TabIndex = 63;
		this.label9.AutoSize = true;
		this.label9.Location = new System.Drawing.Point(16, 90);
		this.label9.Name = "label9";
		this.label9.Size = new System.Drawing.Size(23, 13);
		this.label9.TabIndex = 64;
		this.label9.Text = "Bar";
		this.button4.Location = new System.Drawing.Point(60, 8);
		this.button4.Name = "button4";
		this.button4.Size = new System.Drawing.Size(75, 23);
		this.button4.TabIndex = 66;
		this.button4.Text = "Gönder";
		this.button4.UseVisualStyleBackColor = true;
		this.button4.Click += new System.EventHandler(button4_Click_1);
		this.label8.AutoSize = true;
		this.label8.Location = new System.Drawing.Point(16, 65);
		this.label8.Name = "label8";
		this.label8.Size = new System.Drawing.Size(27, 13);
		this.label8.TabIndex = 65;
		this.label8.Text = "Max";
		this.label7.AutoSize = true;
		this.label7.Location = new System.Drawing.Point(16, 37);
		this.label7.Name = "label7";
		this.label7.Size = new System.Drawing.Size(24, 13);
		this.label7.TabIndex = 64;
		this.label7.Text = "Min";
		this.label7.Click += new System.EventHandler(label7_Click);
		this.textBox6.Location = new System.Drawing.Point(49, 60);
		this.textBox6.Name = "textBox6";
		this.textBox6.Size = new System.Drawing.Size(100, 20);
		this.textBox6.TabIndex = 63;
		this.textBox5.Location = new System.Drawing.Point(49, 34);
		this.textBox5.Name = "textBox5";
		this.textBox5.Size = new System.Drawing.Size(100, 20);
		this.textBox5.TabIndex = 62;
		this.textBox7.Location = new System.Drawing.Point(49, 88);
		this.textBox7.Name = "textBox7";
		this.textBox7.Size = new System.Drawing.Size(100, 20);
		this.textBox7.TabIndex = 67;
		base.AutoScaleDimensions = new System.Drawing.SizeF(6f, 13f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.BackColor = System.Drawing.SystemColors.GradientInactiveCaption;
		base.ClientSize = new System.Drawing.Size(1402, 730);
		base.Controls.Add(this.progressBar1);
		base.Controls.Add(this.label5);
		base.Controls.Add(this.pictureBox4);
		base.Controls.Add(this.pictureBox2);
		base.Controls.Add(this.panel3);
		base.Controls.Add(this.panel2);
		base.Controls.Add(this.pictureBox1);
		base.Controls.Add(this.statusStrip1);
		base.Controls.Add(this.chart3);
		base.Controls.Add(this.chart2);
		base.Controls.Add(this.chart1);
		base.Controls.Add(this.panel1);
		base.Controls.Add(this.panel4);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		this.MinimumSize = new System.Drawing.Size(900, 760);
		base.Name = "Form1";
		this.Text = "AquaTest";
		base.FormClosing += new System.Windows.Forms.FormClosingEventHandler(Form1_FormClosing);
		base.FormClosed += new System.Windows.Forms.FormClosedEventHandler(Form1_FormClosed);
		base.Load += new System.EventHandler(Form1_Load);
		base.Resize += new System.EventHandler(Form1_Resize);
		this.statusStrip1.ResumeLayout(false);
		this.statusStrip1.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.chart1).EndInit();
		((System.ComponentModel.ISupportInitialize)this.pictureBox1).EndInit();
		((System.ComponentModel.ISupportInitialize)this.pictureBox4).EndInit();
		((System.ComponentModel.ISupportInitialize)this.chart2).EndInit();
		((System.ComponentModel.ISupportInitialize)this.chart3).EndInit();
		this.panel1.ResumeLayout(false);
		this.panel1.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.trackBar1).EndInit();
		((System.ComponentModel.ISupportInitialize)this.pictureBox3).EndInit();
		this.panel2.ResumeLayout(false);
		this.panel2.PerformLayout();
		this.panel3.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize)this.pictureBox2).EndInit();
		this.panel4.ResumeLayout(false);
		this.panel4.PerformLayout();
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
