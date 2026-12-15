using System.Net;
using System.Text;
using System.Text.Json;
using NetSentinel.Models;

namespace NetSentinel.Services;

public static class ExportService
{
    private const string CsvHeader = "序号,IP地址,状态,主机名,MAC地址,时延(ms),TTL,发现方式,开放端口,操作系统估计,备注";

    public static async Task ExportCsvAsync(Stream stream, ScanReport report, CancellationToken cancellationToken = default)
    {
        await using var writer = new StreamWriter(stream, new UTF8Encoding(true), 4096, leaveOpen: true);
        await writer.WriteLineAsync(CsvHeader).ConfigureAwait(false);
        var index = 1;
        foreach (var host in report.Results)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fields = new[]
            {
                index.ToString(),
                host.Address,
                host.StatusText,
                host.HostName ?? string.Empty,
                host.MacAddress ?? string.Empty,
                host.LatencyMs?.ToString() ?? string.Empty,
                host.Ttl?.ToString() ?? string.Empty,
                host.DiscoveryMethod ?? string.Empty,
                host.OpenPortsDisplay == "—" ? string.Empty : host.OpenPortsDisplay,
                host.OsGuess ?? string.Empty,
                host.Note ?? string.Empty
            };
            await writer.WriteLineAsync(string.Join(",", fields.Select(EscapeCsv))).ConfigureAwait(false);
            index++;
        }
    }

    public static async Task ExportJsonAsync(
        Stream stream,
        ScanReport report,
        CancellationToken cancellationToken = default)
    {
        var document = new JsonExportDocument
        {
            Product = AppInfo.ProductName,
            ProductName = AppInfo.ChineseName,
            Version = AppInfo.Version,
            GeneratedAt = DateTimeOffset.Now,
            Report = report
        };

        await JsonSerializer
            .SerializeAsync(stream, document, AppJsonContext.Default.JsonExportDocument, cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task ExportHtmlAsync(
        Stream stream,
        ScanReport report,
        CancellationToken cancellationToken = default)
    {
        var html = BuildHtml(report);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
        await writer.WriteAsync(html.AsMemory(), cancellationToken).ConfigureAwait(false);
    }

    private static string BuildHtml(ScanReport report)
    {
        var generated = DateTimeOffset.Now.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        var target = WebUtility.HtmlEncode(report.TargetInput).Replace("\r", string.Empty).Replace("\n", "<br/>");
        var cancelledNotice = report.Cancelled
            ? "<div class=\"notice\">本次扫描在完成前被取消，以下数据仅包含已经探测完成的主机。</div>"
            : string.Empty;

        var rows = new StringBuilder();
        var row = 1;
        foreach (var host in report.Results)
        {
            var statusClass = host.Status switch
            {
                HostStatus.Alive => "alive",
                HostStatus.Error => "error",
                HostStatus.Skipped => "skipped",
                _ => "offline"
            };

            rows.Append($"<tr><td class=\"muted\">{row}</td>")
                .Append($"<td><span class=\"status {statusClass}\">{Encode(host.StatusText)}</span></td>")
                .Append($"<td class=\"mono\">{Encode(host.Address)}</td>")
                .Append($"<td>{Encode(host.HostNameDisplay)}</td>")
                .Append($"<td class=\"mono\">{Encode(host.MacDisplay)}</td>")
                .Append($"<td>{Encode(host.LatencyDisplay)}</td>")
                .Append($"<td>{Encode(host.TtlDisplay)}</td>")
                .Append($"<td>{Encode(host.DiscoveryDisplay)}</td>")
                .Append($"<td class=\"mono\">{Encode(host.OpenPortsDisplay)}</td>")
                .Append($"<td>{Encode(host.OsGuessDisplay)}</td>")
                .Append($"<td class=\"muted\">{Encode(host.NoteDisplay)}</td></tr>");
            row++;
        }

        var html = HtmlTemplate
            .Replace("%%TARGET%%", target, StringComparison.Ordinal)
            .Replace("%%MODE%%", Encode(report.ModeDisplay), StringComparison.Ordinal)
            .Replace("%%STARTED%%", Encode(report.StartedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")), StringComparison.Ordinal)
            .Replace("%%DURATION%%", Encode(report.DurationDisplay), StringComparison.Ordinal)
            .Replace("%%TOTAL%%", report.TotalTargets.ToString(), StringComparison.Ordinal)
            .Replace("%%ALIVE%%", report.AliveCount.ToString(), StringComparison.Ordinal)
            .Replace("%%OFFLINE%%", report.OfflineCount.ToString(), StringComparison.Ordinal)
            .Replace("%%ERRORS%%", (report.ErrorCount + report.SkippedCount).ToString(), StringComparison.Ordinal)
            .Replace("%%CANCELLED%%", cancelledNotice, StringComparison.Ordinal)
            .Replace("%%ROWS%%", rows.ToString(), StringComparison.Ordinal)
            .Replace("%%VERSION%%", Encode(AppInfo.Version), StringComparison.Ordinal)
            .Replace("%%GENERATED%%", Encode(generated), StringComparison.Ordinal);
        return html;
    }

    private const string HtmlTemplate = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width, initial-scale=1"/>
<title>NetSentinel 网络主机存活扫描报告</title>
<style>
:root { --ink:#e8f0f7; --muted:#98a9bc; --line:#1e3448; --panel:#0f2031; --bg:#071320; --teal:#2dd4bf; --green:#34d399; --red:#fb7185; --amber:#fbbf24; --blue:#60a5fa; }
* { box-sizing: border-box; }
html, body { margin:0; padding:0; }
body { background:#dbe7f1; color:#0f1e2e; font-family:"Microsoft YaHei UI","Microsoft YaHei","Segoe UI",Arial,sans-serif; line-height:1.65; }
.page { max-width:1240px; margin:28px auto; background:var(--bg); color:var(--ink); border-radius:18px; overflow:hidden; box-shadow:0 24px 70px rgba(8,25,43,.26); }
.hero { padding:30px 38px 34px; background:linear-gradient(130deg,#0b3044 0%,#091c30 52%,#071320 100%); position:relative; overflow:hidden; }
.hero:after { content:""; position:absolute; width:420px; height:420px; border-radius:50%; right:-120px; top:-200px; border:1px solid rgba(45,212,191,.18); box-shadow:0 0 0 70px rgba(45,212,191,.035), 0 0 0 140px rgba(45,212,191,.025); }
.brand { display:flex; align-items:center; gap:14px; margin-bottom:30px; position:relative; z-index:1; }
.brand svg { width:48px; height:48px; flex:none; }
.brand strong { display:block; font-size:20px; letter-spacing:.3px; }
.brand span { color:var(--muted); font-size:12px; }
.hero h1 { margin:0 0 8px; font-size:31px; letter-spacing:.4px; position:relative; z-index:1; }
.hero p { margin:0; color:#b7c7d7; font-size:14px; position:relative; z-index:1; }
.content { padding:28px 38px 38px; }
.meta { display:grid; grid-template-columns:repeat(4,minmax(0,1fr)); gap:12px; margin:22px 0; }
.meta div { background:var(--panel); border:1px solid var(--line); border-radius:10px; padding:12px 15px; min-width:0; }
.meta span { display:block; color:var(--muted); font-size:11px; margin-bottom:3px; }
.meta strong { font-size:13px; font-weight:600; word-break:break-word; }
.stats { display:grid; grid-template-columns:repeat(4,minmax(0,1fr)); gap:12px; margin:22px 0 26px; }
.stat { background:var(--panel); border:1px solid var(--line); border-radius:12px; padding:16px 18px; }
.stat span { display:block; color:var(--muted); font-size:12px; }
.stat strong { display:block; font-size:28px; margin-top:4px; line-height:1.2; }
.stat.alive strong { color:var(--green); } .stat.offline strong { color:#9fb1c3; } .stat.total strong { color:var(--blue); } .stat.error strong { color:var(--amber); }
.section-title { display:flex; align-items:center; gap:9px; margin:26px 0 12px; font-size:17px; font-weight:700; }
.section-title:before { content:""; display:inline-block; width:4px; height:17px; background:var(--teal); border-radius:4px; }
.table-wrap { border:1px solid var(--line); border-radius:12px; overflow:auto; background:#0b1b2b; }
table { border-collapse:collapse; width:100%; min-width:1080px; font-size:12.5px; }
th { position:sticky; top:0; background:#102538; color:#a8bccd; font-weight:600; text-align:left; padding:11px 12px; border-bottom:1px solid var(--line); white-space:nowrap; }
td { padding:10px 12px; border-bottom:1px solid rgba(30,52,72,.7); vertical-align:top; word-break:break-word; }
tr:last-child td { border-bottom:none; }
tbody tr:nth-child(even) { background:rgba(20,46,66,.28); }
.status { display:inline-flex; align-items:center; gap:6px; white-space:nowrap; font-weight:600; }
.status:before { content:""; width:7px; height:7px; border-radius:50%; background:#64748b; }
.status.alive { color:var(--green); } .status.alive:before { background:var(--green); }
.status.offline { color:#9fb1c3; } .status.offline:before { background:#64748b; }
.status.error { color:var(--red); } .status.error:before { background:var(--red); }
.status.skipped { color:var(--amber); } .status.skipped:before { background:var(--amber); }
.mono { font-family:"Cascadia Mono","Consolas","Courier New",monospace; font-size:12px; }
.muted { color:var(--muted); }
.notice { margin:16px 0; padding:12px 14px; border:1px solid rgba(251,191,36,.35); background:rgba(251,191,36,.08); color:#fbd38d; border-radius:9px; font-size:13px; }
.footer { margin-top:28px; padding-top:16px; border-top:1px solid var(--line); color:#7f94a8; font-size:11.5px; display:flex; justify-content:space-between; gap:20px; flex-wrap:wrap; }
.tag { display:inline-block; padding:2px 8px; border-radius:999px; background:rgba(45,212,191,.1); color:#7de8dc; font-size:11px; }
@media (max-width:820px) { .page{margin:0;border-radius:0;} .hero,.content{padding-left:20px;padding-right:20px;} .meta,.stats{grid-template-columns:repeat(2,minmax(0,1fr));} }
@media print { body{background:#fff;} .page{margin:0;box-shadow:none;border-radius:0;} .table-wrap{overflow:visible;} th{position:static;} }
</style>
</head>
<body>
<div class="page">
  <header class="hero">
    <div class="brand">
      <svg viewBox="0 0 64 64" aria-hidden="true"><defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#7df3e8"/><stop offset="1" stop-color="#249fdd"/></linearGradient></defs><rect width="64" height="64" rx="14" fill="#071522"/><circle cx="32" cy="30" r="22" fill="none" stroke="#2dd4bf" stroke-opacity=".35" stroke-width="1.4"/><circle cx="32" cy="30" r="14" fill="none" stroke="#2dd4bf" stroke-opacity=".55" stroke-width="1.4"/><path d="M32 9c12 0 20 8 20 18 0 12-10 21-20 28C22 48 12 39 12 27 12 17 20 9 32 9Z" fill="none" stroke="url(#g)" stroke-width="3"/><path d="M20 32h7l4-9 6 18 4-9h7" fill="none" stroke="#f1fbff" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/></svg>
      <div><strong>NetSentinel</strong><span>网络主机存活扫描系统</span></div>
    </div>
    <h1>网络主机存活扫描报告</h1>
    <p>基于 ICMP、TCP 与 ARP 多路径探测的主机发现与安全分析结果</p>
  </header>
  <main class="content">
    %%CANCELLED%%
    <div class="meta">
      <div><span>扫描目标</span><strong>%%TARGET%%</strong></div>
      <div><span>扫描模式</span><strong>%%MODE%%</strong></div>
      <div><span>开始时间</span><strong>%%STARTED%%</strong></div>
      <div><span>扫描耗时</span><strong>%%DURATION%%</strong></div>
    </div>
    <div class="stats">
      <div class="stat total"><span>目标总数</span><strong>%%TOTAL%%</strong></div>
      <div class="stat alive"><span>在线主机</span><strong>%%ALIVE%%</strong></div>
      <div class="stat offline"><span>离线主机</span><strong>%%OFFLINE%%</strong></div>
      <div class="stat error"><span>错误 / 跳过</span><strong>%%ERRORS%%</strong></div>
    </div>

    <div class="section-title">探测结果</div>
    <div class="table-wrap">
      <table>
        <thead>
          <tr>
            <th>#</th><th>状态</th><th>IP 地址</th><th>主机名</th><th>MAC 地址</th><th>时延</th><th>TTL</th><th>发现方式</th><th>开放端口</th><th>系统估计</th><th>备注</th>
          </tr>
        </thead>
        <tbody>
%%ROWS%%
        </tbody>
      </table>
    </div>

    <div class="footer">
      <div>NetSentinel v%%VERSION%% · 本报告由系统自动生成 · %%GENERATED%%</div>
      <div><span class="tag">仅限授权网络</span> 扫描结果仅供授权范围内的安全评估使用</div>
    </div>
  </main>
</div>
</body>
</html>
""";

    private static string EscapeCsv(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }

    private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
