using System;
using System.Globalization;
using System.IO;
using cAlgo.API;
using cAlgo.API.Internals;

/*
 * XAU/USD Data Exporter cBot v4
 * - Export CSV mỗi khi nến M1 đóng
 * - Datetime trong CSV là giờ VN (UTC+7)
 * - Không trade, chỉ export data
 * - File lưu tại: ~/cAlgo/Data/cBots/XAUDataExporter/
 *
 * CÁCH CÀI:
 * 1. Mở cTrader → Automate tab → New cBot
 * 2. Đặt tên: XAUDataExporter
 * 3. Xóa code mặc định, paste toàn bộ code này vào
 * 4. Build (Ctrl+B)
 * 5. Chạy cBot trên chart XAU/USD bất kỳ timeframe nào
 */

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class XAUDataExporter : Robot
    {
        // ── Cài đặt số nến export ──────────────────────────────────────
        [Parameter("D1 candles",  DefaultValue = 10)]  public int D1Count  { get; set; }
        [Parameter("H4 candles",  DefaultValue = 21)]  public int H4Count  { get; set; }
        [Parameter("H1 candles",  DefaultValue = 72)]  public int H1Count  { get; set; }
        [Parameter("M30 candles", DefaultValue = 96)]  public int M30Count { get; set; }
        [Parameter("M5 candles",  DefaultValue = 144)] public int M5Count  { get; set; }
        [Parameter("M1 candles",  DefaultValue = 240)] public int M1Count  { get; set; }
        // ──────────────────────────────────────────────────────────────

        private const int VN_OFFSET_HOURS = 7; // UTC+7
        private const string Version = "v4";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private string _exportDir;
        private Bars _d1, _h4, _h1, _m30, _m5, _m1;

        protected override void OnStart()
        {
           // Thay đoạn này trong OnStart()
_exportDir = Path.Combine(
    Environment.GetEnvironmentVariable("HOME") ?? 
    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    "cAlgo", "Data", "cBots", "XAUDataExporter"
);
            Directory.CreateDirectory(_exportDir); // Tạo folder nếu chưa có

            _d1  = MarketData.GetBars(TimeFrame.Daily,    Symbol.Name);
            _h4  = MarketData.GetBars(TimeFrame.Hour4,    Symbol.Name);
            _h1  = MarketData.GetBars(TimeFrame.Hour,     Symbol.Name);
            _m30 = MarketData.GetBars(TimeFrame.Minute30, Symbol.Name);
            _m5  = MarketData.GetBars(TimeFrame.Minute5,  Symbol.Name);
            _m1  = MarketData.GetBars(TimeFrame.Minute,   Symbol.Name);

            // Mỗi khung thời gian chỉ export lại file của chính nó khi nến đóng,
            // thay vì ghi lại cả 6 file mỗi phút.
            _d1.BarOpened  += (a) => ExportOne(_d1,  "D1",  D1Count,  "d1_close");
            _h4.BarOpened  += (a) => ExportOne(_h4,  "H4",  H4Count,  "h4_close");
            _h1.BarOpened  += (a) => ExportOne(_h1,  "H1",  H1Count,  "h1_close");
            _m30.BarOpened += (a) => ExportOne(_m30, "M30", M30Count, "m30_close");
            _m5.BarOpened  += (a) => ExportOne(_m5,  "M5",  M5Count,  "m5_close");
            _m1.BarOpened  += (a) => ExportOne(_m1,  "M1",  M1Count,  "m1_close");

            Print($"✅ XAUDataExporter {Version} started");
            Print($"   Export folder : {_exportDir}");
            Print($"   Timezone      : UTC+7 (Asia/Ho_Chi_Minh)");
            Print($"   Series        : D1×{D1Count} | H4×{H4Count} | H1×{H1Count} | M30×{M30Count} | M5×{M5Count} | M1×{M1Count}");

            ExportAll("startup");
        }

        private void ExportAll(string trigger)
        {
            try
            {
                ExportBars(_d1,  "D1",  D1Count);
                ExportBars(_h4,  "H4",  H4Count);
                ExportBars(_h1,  "H1",  H1Count);
                ExportBars(_m30, "M30", M30Count);
                ExportBars(_m5,  "M5",  M5Count);
                ExportBars(_m1,  "M1",  M1Count);

                WriteLastUpdate(trigger);

                var vnNow = Server.Time.AddHours(VN_OFFSET_HOURS);
                Print($"[{vnNow.ToString("HH:mm:ss", Inv)} VN] ✓ Exported — {trigger}");
            }
            catch (Exception ex)
            {
                Print($"❌ Export error: {ex.Message}");
            }
        }

        private void ExportOne(Bars bars, string label, int count, string trigger)
        {
            try
            {
                ExportBars(bars, label, count);

                var vnNow = Server.Time.AddHours(VN_OFFSET_HOURS);
                Print($"[{vnNow.ToString("HH:mm:ss", Inv)} VN] ✓ {label} — {trigger}");
            }
            catch (Exception ex)
            {
                Print($"❌ Export error ({label}): {ex.Message}");
            }
        }

        protected override void OnTick()
        {
            try { WriteLastUpdate("tick"); }
            catch (Exception ex) { Print($"❌ Tick update error: {ex.Message}"); }
        }

        private void WriteLastUpdate(string trigger)
        {
            var vnNow  = Server.Time.AddHours(VN_OFFSET_HOURS);
            var spread = Math.Round((Symbol.Ask - Symbol.Bid) / Symbol.PipSize * Symbol.PipValue, 2);
            var tsFile = Path.Combine(_exportDir, "last_update.txt");

            var content =
                $"datetime : {vnNow.ToString("yyyy-MM-dd HH:mm:ss", Inv)}\n" +
                $"timezone : UTC+7 (Asia/Ho_Chi_Minh)\n"                     +
                $"trigger  : {trigger}\n"                                    +
                $"symbol   : {Symbol.Name}\n"                               +
                $"bid      : {Symbol.Bid.ToString("F2", Inv)}\n"            +
                $"ask      : {Symbol.Ask.ToString("F2", Inv)}\n"           +
                $"spread   : ${spread.ToString("F2", Inv)}";

            WriteAtomic(tsFile, content);
        }

        private void ExportBars(Bars bars, string label, int count)
        {
            if (bars == null || bars.Count == 0) return;

            var filePath = Path.Combine(_exportDir, $"XAU_{label}.csv");
            int startIdx = Math.Max(0, bars.Count - count);

            var sb = new System.Text.StringBuilder();
            sb.Append("# timezone: UTC+7 (Asia/Ho_Chi_Minh)\n");
            sb.Append("datetime,open,high,low,close,volume\n");

            for (int i = startIdx; i < bars.Count; i++)
            {
                var vnTime = bars[i].OpenTime.AddHours(VN_OFFSET_HOURS);
                sb.Append(vnTime.ToString("yyyy-MM-dd HH:mm:ss", Inv)).Append(',')
                  .Append(bars[i].Open.ToString("F2", Inv)).Append(',')
                  .Append(bars[i].High.ToString("F2", Inv)).Append(',')
                  .Append(bars[i].Low.ToString("F2", Inv)).Append(',')
                  .Append(bars[i].Close.ToString("F2", Inv)).Append(',')
                  .Append(bars[i].TickVolume.ToString(Inv)).Append('\n');
            }

            WriteAtomic(filePath, sb.ToString());
        }

        // Ghi ra file tạm rồi đổi tên đè lên file đích, để dashboard không bao giờ
        // đọc phải file đang ghi dở.
        private static void WriteAtomic(string path, string content)
        {
            // Phải dùng tên đầy đủ System.IO.File vì cAlgo.API cũng có kiểu tên File.
            var tmp = path + ".tmp";
            System.IO.File.WriteAllText(tmp, content);

            if (System.IO.File.Exists(path))
                System.IO.File.Replace(tmp, path, null); // đổi chỗ nguyên tử trên Windows
            else
                System.IO.File.Move(tmp, path);
        }

        protected override void OnStop()
        {
            Print($"👋 XAUDataExporter {Version} stopped.");
        }
    }
}