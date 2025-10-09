// ====== C# Console: Serial -> dashboard.html with embedded JSON ======
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace PlantLightMonitor
{
    class Sample
    {
        [JsonPropertyName("ts")] public double Ts { get; set; }
        [JsonPropertyName("lux")] public double Lux { get; set; }
        [JsonPropertyName("r")] public int R { get; set; }
        [JsonPropertyName("g")] public int G { get; set; }
        [JsonPropertyName("b")] public int B { get; set; }
        [JsonPropertyName("c")] public int C { get; set; }
        [JsonPropertyName("cct")] public int Cct { get; set; }
    }

    internal class Program
    {
        // Keep the most recent N samples to bound file size
        const int MAX_SAMPLES = 500;

        static void Main(string[] args)
        {
          

            Console.WriteLine("=== Plant Light Monitor (TCS34725) ===");
            Console.WriteLine("This app reads NDJSON from Arduino over Serial and writes dashboard.html");
            Console.WriteLine();

            // 1) Choose COM port
            string[] ports = SerialPort.GetPortNames();
            if (ports.Length == 0)
            {
                Console.WriteLine("No COM ports found. Plug in your Arduino and try again.");
                Pause();
                return;
            }

            Console.WriteLine("Available ports:");
            for (int i = 0; i < ports.Length; i++) Console.WriteLine($"  [{i}] {ports[i]}");
            Console.Write($"Select port [0-{ports.Length - 1}]: ");
            int sel = 0;
            string selText = Console.ReadLine();
            if (!int.TryParse(selText, out sel) || sel < 0 || sel >= ports.Length)
            {
                Console.WriteLine("Invalid selection.");
                Pause();
                return;
            }

            string portName = ports[sel];
            Console.WriteLine($"Opening {portName} @ 115200...");
            var sp = new SerialPort(portName, 115200);
            sp.NewLine = "\n";
            sp.ReadTimeout = 2000;

            var data = new List<Sample>(MAX_SAMPLES);
            string outDir = Path.Combine(AppContext.BaseDirectory, "plant_monitor");
            Directory.CreateDirectory(outDir);
            string htmlPath = Path.Combine(outDir, "dashboard.html");

            bool firstOpen = true;

            try
            {
                sp.Open();
                Console.WriteLine("Reading... (Press Ctrl+C to stop)");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Failed to open port: " + ex.Message);
                Pause();
                return;
            }

            // Main loop: read lines, parse JSON, append, write HTML each update
            while (true)
            {
                try
                {
                    string line = sp.ReadLine()?.Trim();
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    // Validate it's JSON-ish (quick guard)
                    if (!line.StartsWith("{") || !line.EndsWith("}"))
                        continue;

                    // Parse into Sample
                    Sample s = null;
                    try
                    {
                        s = JsonSerializer.Deserialize<Sample>(line);
                    }
                    catch
                    {
                        // ignore malformed line
                        continue;
                    }

                    if (s == null) continue;

                    data.Add(s);
                    if (data.Count > MAX_SAMPLES) data.RemoveAt(0);

                    // Write/refresh the HTML with embedded JSON
                    string json = JsonSerializer.Serialize(
                        data,
                        new JsonSerializerOptions { WriteIndented = false }
                    );

                    File.WriteAllText(htmlPath, BuildHtml(json));

                    // On first write, open the browser
                    if (firstOpen)
                    {
                        firstOpen = false;
                        OpenInBrowser(htmlPath);
                        Console.WriteLine($"Opened dashboard: {htmlPath}");
                        Console.WriteLine("Leave the browser open; the page auto-refreshes every 3s.");
                    }

                    // Console status
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] lux={s.Lux:F1}  cct={s.Cct}K  r={s.R} g={s.G} b={s.B} c={s.C}");
                }
                catch (TimeoutException)
                {
                    // just continue
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Read error: " + ex.Message);
                    Thread.Sleep(250);
                }
            }
        }

        static string BuildHtml(string jsonArray)
        {
            // Minimal, valid, self-contained HTML with embedded JSON
            // - <script id='data' type='application/json'> holds the dataset
            // - A simple canvas chart for LUX
            // - A summary and a table of latest 20 rows
            // - Auto-refresh every 3s to reflect file rewrites
            return @"<!DOCTYPE html>
<html lang=""en"">
<head>
  <meta charset=""utf-8"">
  <meta http-equiv=""X-UA-Compatible"" content=""IE=edge"">
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
  <title>Plant Light Monitor — TCS34725</title>
  <meta http-equiv=""refresh"" content=""3"">
 
</head>
<body>
  <h1>Plant Light Monitor — TCS34725</h1>
  <div class=""muted"">Auto-refreshes every 3 seconds. Keep this page open.</div>

  <div class=""grid"">
    <div class=""card"">
      <h2 style=""margin-top:0"">Illuminance (lux)</h2>
      <canvas id=""chart"" width=""900"" height=""240""></canvas>
      <div class=""metrics"" id=""metrics""></div>
    </div>
<div id=""colorbox"" style=""width:100px;height:100px;border-radius:8px;border:1px solid #ccc;""></div>

    <div class=""card"">
      <h3 style=""margin-top:0"">Latest Samples</h3>
      <table id=""table"">
        <thead>
          <tr>
            <th>#</th><th>t (s)</th><th>lux</th><th>cct (K)</th><th>r</th><th>g</th><th>b</th><th>c</th>
          </tr>
        </thead>
        <tbody></tbody>
      </table>
    </div>
  </div>

  <script id=""data"" type=""application/json"">" + jsonArray + @"</script>
  <script>
    const raw = document.getElementById('data').textContent;
    let data = [];
    try { data = JSON.parse(raw); } catch(e) { data = []; }

    // Limit table to latest 20 rows
    const latest = data.slice(-20);
//make a color inidactor in display window
if (data.length > 0) {
  const d = data[data.length - 1];
  const r = Math.min(255, d.r / d.c * 255 || 0);
  const g = Math.min(255, d.g / d.c * 255 || 0);
  const b = Math.min(255, d.b / d.c * 255 || 0);
  document.getElementById('colorbox').style.backgroundColor = `rgb(${r|0},${g|0},${b|0})`;
}

    // Compute metrics
    function stats(arr) {
      if (!arr.length) return {min:0,max:0,avg:0,last:0};
      const xs = arr.map(d => d.lux);
      const last = xs[xs.length-1];
      const min = Math.min(...xs);
      const max = Math.max(...xs);
      const avg = xs.reduce((a,b)=>a+b,0)/xs.length;
      return {min, max, avg, last};
    }
    const S = stats(data);

    // Render metrics
    const M = document.getElementById('metrics');
    function metric(label, val) {
      const div = document.createElement('div');
      div.className = 'metric';
      div.innerHTML = `<div class=""muted"">${label}</div><div style=""font-size:20px;font-weight:600"">${val}</div>`;
      return div;
    }
    M.appendChild(metric('Lux (latest)', S.last.toFixed(1)));
    M.appendChild(metric('Lux avg (N='+data.length+')', S.avg.toFixed(1)));
    M.appendChild(metric('Lux min', S.min.toFixed(1)));
    M.appendChild(metric('Lux max', S.max.toFixed(1)));

    // Render table
    const TB = document.querySelector('#table tbody');
    latest.forEach((d, i) => {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${data.length - latest.length + i + 1}</td>
                      <td>${d.ts.toFixed(1)}</td>
                      <td>${d.lux.toFixed(1)}</td>
                      <td>${d.cct}</td>
                      <td>${d.r}</td><td>${d.g}</td><td>${d.b}</td><td>${d.c}</td>`;
      TB.appendChild(tr);
    });

    // Draw simple line chart of lux vs index
    const canvas = document.getElementById('chart');
    const ctx = canvas.getContext('2d');
    const W = canvas.width, H = canvas.height;

    function drawGrid() {
      ctx.clearRect(0,0,W,H);
      ctx.strokeStyle = '#eee';
      ctx.lineWidth = 1;
      for (let y=0; y<=5; y++) {
        const yy = y * (H/5);
        ctx.beginPath(); ctx.moveTo(0, yy); ctx.lineTo(W, yy); ctx.stroke();
      }
    }

    function drawLine(xs) {
      if (!xs.length) return;
      const min = Math.min(...xs);
      const max = Math.max(...xs);
      const pad = (max - min) * 0.1 || 1;
      const lo = min - pad, hi = max + pad;

      ctx.strokeStyle = '#333';
      ctx.lineWidth = 2;
      ctx.beginPath();
      xs.forEach((v, i) => {
        const x = i * (W / Math.max(xs.length - 1, 1));
        const y = H - ((v - lo) / (hi - lo)) * H;
        if (i === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
      });
      ctx.stroke();
    }

    drawGrid();
    drawLine(data.map(d => d.lux));
  </script>
</body>
</html>";
        }

        static void OpenInBrowser(string path)
        {
            try
            {
#if NET6_0_OR_GREATER
                // Cross-platform open
                var psi = new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true
                };
                Process.Start(psi);
#else
                Process.Start(path);
#endif
            }
            catch (Exception ex)
            {
                Console.WriteLine("Could not open browser: " + ex.Message);
            }
        }

        static void Pause()
        {
            Console.WriteLine("Press Enter to exit...");
            Console.ReadLine();
        }
    }
}

