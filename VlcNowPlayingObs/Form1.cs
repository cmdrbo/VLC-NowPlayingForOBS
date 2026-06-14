using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace VlcNowPlayingObs;

public partial class Form1 : Form
{
    private const string StoppedClearOutput = "Clear output";
    private const string StoppedShowNothing = "Show Nothing playing";
    private const string StoppedKeepLastTrack = "Keep last track";

    private readonly HttpClient _httpClient = new();
    private readonly System.Windows.Forms.Timer _timer = new();

    private TextBox txtHost = new();
    private TextBox txtPort = new();
    private TextBox txtPassword = new();
    private TextBox txtOutputFolder = new();
    private TextBox txtRefreshInterval = new();
    private TextBox txtOutputFormat = new();

    private ComboBox cboStoppedBehavior = new();

    private Button btnBrowse = new();
    private Button btnOpenOutputFolder = new();
    private Button btnTestConnection = new();
    private Button btnStart = new();
    private Button btnStop = new();

    private Label lblStatus = new();
    private Label lblFiles = new();

    private bool _isPolling = false;

    private string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VlcNowPlayingObs");

    private string SettingsPath =>
        Path.Combine(SettingsDirectory, "settings.json");

    public Form1()
    {
        InitializeComponent();
        BuildUi();
        LoadSettings();

        _timer.Interval = GetRefreshInterval();
        _timer.Tick += async (_, _) => await PollVlcAndWriteFilesAsync();

        FormClosing += (_, _) => SaveSettings();
    }

    private void BuildUi()
    {
        Text = "VLC Now Playing for OBS";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(790, 625);

        Controls.Clear();

        var title = new Label
        {
            Text = "VLC Now Playing for OBS",
            Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 20)
        };

        Controls.Add(title);

        AddLabel("VLC host:", 20, 70);
        txtHost = AddTextBox("127.0.0.1", 185, 66, 520);

        AddLabel("VLC port:", 20, 110);
        txtPort = AddTextBox("8080", 185, 106, 520);

        AddLabel("VLC password:", 20, 150);
        txtPassword = AddTextBox("obsvlc123", 185, 146, 520);
        txtPassword.UseSystemPasswordChar = true;

        AddLabel("Output folder:", 20, 190);
        txtOutputFolder = AddTextBox(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VLC Now Playing OBS"),
            185,
            186,
            405
        );

        btnBrowse = new Button
        {
            Text = "Browse",
            Location = new Point(600, 185),
            Size = new Size(85, 32)
        };
        btnBrowse.Click += BtnBrowse_Click;
        Controls.Add(btnBrowse);

        btnOpenOutputFolder = new Button
        {
            Text = "Open",
            Location = new Point(695, 185),
            Size = new Size(65, 32)
        };
        btnOpenOutputFolder.Click += BtnOpenOutputFolder_Click;
        Controls.Add(btnOpenOutputFolder);

        AddLabel("Refresh interval ms:", 20, 230);
        txtRefreshInterval = AddTextBox("1000", 185, 226, 160);

        AddLabel("When VLC stopped:", 20, 270);
        cboStoppedBehavior = new ComboBox
        {
            Location = new Point(185, 266),
            Size = new Size(260, 27),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        cboStoppedBehavior.Items.AddRange(new object[]
        {
            StoppedClearOutput,
            StoppedShowNothing,
            StoppedKeepLastTrack
        });
        cboStoppedBehavior.SelectedItem = StoppedClearOutput;
        Controls.Add(cboStoppedBehavior);

        AddLabel("Output format:", 20, 320);

        txtOutputFormat = new TextBox
        {
            Text = "{artist} - {title}\r\n{album} | {time} / {length} | {playlist_position}",
            Location = new Point(185, 315),
            Size = new Size(575, 80),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical
        };
        Controls.Add(txtOutputFormat);

        var placeholders = new Label
        {
            Text = "Placeholders: {artist}, {title}, {title_no_ext}, {album}, {filename}, {filename_no_ext}, {state}, {time}, {length}, {remaining}, {progress}, {playlist_index}, {playlist_total}, {playlist_position}, {display_title}",
            Location = new Point(185, 405),
            Size = new Size(575, 50)
        };
        Controls.Add(placeholders);

        btnTestConnection = new Button
        {
            Text = "Test Connection",
            Location = new Point(20, 480),
            Size = new Size(140, 35)
        };
        btnTestConnection.Click += async (_, _) => await TestConnectionAsync();
        Controls.Add(btnTestConnection);

        btnStart = new Button
        {
            Text = "Start",
            Location = new Point(175, 480),
            Size = new Size(100, 35)
        };
        btnStart.Click += BtnStart_Click;
        Controls.Add(btnStart);

        btnStop = new Button
        {
            Text = "Stop",
            Location = new Point(290, 480),
            Size = new Size(100, 35),
            Enabled = false
        };
        btnStop.Click += BtnStop_Click;
        Controls.Add(btnStop);

        lblStatus = new Label
        {
            Text = "Status: Not started",
            AutoSize = false,
            Location = new Point(20, 540),
            Size = new Size(740, 25)
        };
        Controls.Add(lblStatus);

        lblFiles = new Label
        {
            Text = "Files: not generated yet",
            AutoSize = false,
            Location = new Point(20, 570),
            Size = new Size(740, 40)
        };
        Controls.Add(lblFiles);
    }

    private Label AddLabel(string text, int x, int y)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y + 4)
        };

        Controls.Add(label);
        return label;
    }

    private TextBox AddTextBox(string text, int x, int y, int width)
    {
        var textBox = new TextBox
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, 27)
        };

        Controls.Add(textBox);
        return textBox;
    }

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose where now-playing.txt and now-playing.html will be saved",
            SelectedPath = txtOutputFolder.Text
        };

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            txtOutputFolder.Text = dialog.SelectedPath;
            SaveSettings();
        }
    }

    private void BtnOpenOutputFolder_Click(object? sender, EventArgs e)
    {
        try
        {
            Directory.CreateDirectory(txtOutputFolder.Text);

            Process.Start(new ProcessStartInfo
            {
                FileName = txtOutputFolder.Text,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            lblStatus.Text = $"Status: Could not open folder - {ex.Message}";
        }
    }

    private async Task TestConnectionAsync()
    {
        SaveSettings();

        btnTestConnection.Enabled = false;
        lblStatus.Text = "Status: Testing VLC connection...";

        try
        {
            var root = await GetVlcJsonAsync("/requests/status.json");

            var state = root?["state"]?.ToString() ?? "unknown";
            var version = root?["version"]?.ToString() ?? "unknown";
            var currentPlaylistId = root?["currentplid"]?.ToString() ?? "";

            var playlistInfo = await GetPlaylistInfoAsync(currentPlaylistId);

            var playlistText = playlistInfo.TotalItems > 0
                ? $" | Playlist: {playlistInfo.CurrentIndex}/{playlistInfo.TotalItems}"
                : "";

            lblStatus.Text = $"Status: Connected to VLC {version} | State: {state}{playlistText}";
        }
        catch (Exception ex)
        {
            var message = ex.InnerException?.Message ?? ex.Message;
            lblStatus.Text = $"Status: Connection failed - {message}";
        }
        finally
        {
            btnTestConnection.Enabled = true;
        }
    }

    private async void BtnStart_Click(object? sender, EventArgs e)
    {
        SaveSettings();

        Directory.CreateDirectory(txtOutputFolder.Text);

        var interval = GetRefreshInterval();
        _timer.Interval = interval;

        btnStart.Enabled = false;
        btnStop.Enabled = true;

        lblStatus.Text = $"Status: Started | Refresh: {interval} ms";
        _timer.Start();

        await PollVlcAndWriteFilesAsync();
    }

    private void BtnStop_Click(object? sender, EventArgs e)
    {
        _timer.Stop();

        btnStart.Enabled = true;
        btnStop.Enabled = false;

        lblStatus.Text = "Status: Stopped";
        SaveSettings();
    }

    private int GetRefreshInterval()
    {
        if (!int.TryParse(txtRefreshInterval.Text, out var interval))
        {
            interval = 1000;
        }

        interval = Math.Clamp(interval, 250, 60000);
        txtRefreshInterval.Text = interval.ToString();

        return interval;
    }

    private async Task PollVlcAndWriteFilesAsync()
    {
        if (_isPolling)
        {
            return;
        }

        _isPolling = true;

        try
        {
            var root = await GetVlcJsonAsync("/requests/status.json");
            var currentPlaylistId = root?["currentplid"]?.ToString() ?? "";
            var playlistInfo = await GetPlaylistInfoAsync(currentPlaylistId);

            var nowPlaying = BuildNowPlaying(root, playlistInfo);

            var txtPath = Path.Combine(txtOutputFolder.Text, "now-playing.txt");
            var htmlPath = Path.Combine(txtOutputFolder.Text, "now-playing.html");

            if (nowPlaying.ShouldWrite)
            {
                await File.WriteAllTextAsync(txtPath, nowPlaying.Text, Encoding.UTF8);
                await File.WriteAllTextAsync(htmlPath, nowPlaying.Html, Encoding.UTF8);
            }

            lblStatus.Text = nowPlaying.StatusMessage;
            lblFiles.Text = $"Files: {txtPath} | {htmlPath}";
        }
        catch (Exception ex)
        {
            var message = ex.InnerException?.Message ?? ex.Message;
            lblStatus.Text = $"Status: Error - {message}";
        }
        finally
        {
            _isPolling = false;
        }
    }

    private async Task<JsonNode?> GetVlcJsonAsync(string path)
    {
        var url = $"http://{txtHost.Text}:{txtPort.Text}{path}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        var authValue = Convert.ToBase64String(
            Encoding.ASCII.GetBytes($":{txtPassword.Text}")
        );

        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authValue);

        using var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            throw new Exception($"VLC returned {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        var json = await response.Content.ReadAsStringAsync();
        return JsonNode.Parse(json);
    }

    private async Task<PlaylistInfo> GetPlaylistInfoAsync(string currentPlaylistId)
    {
        try
        {
            var playlistRoot = await GetVlcJsonAsync("/requests/playlist.json");

            var items = new List<JsonNode>();
            FlattenPlaylistItems(playlistRoot, items);

            var total = items.Count;

            if (total == 0)
            {
                return new PlaylistInfo(0, 0);
            }

            var currentIndex = 0;

            for (var i = 0; i < items.Count; i++)
            {
                var id = items[i]?["id"]?.ToString();

                if (id == currentPlaylistId)
                {
                    currentIndex = i + 1;
                    break;
                }
            }

            return new PlaylistInfo(currentIndex, total);
        }
        catch
        {
            return new PlaylistInfo(0, 0);
        }
    }

    private void FlattenPlaylistItems(JsonNode? node, List<JsonNode> items)
    {
        if (node is null)
        {
            return;
        }

        if (node["children"] is JsonArray children && children.Count > 0)
        {
            foreach (var child in children)
            {
                FlattenPlaylistItems(child, items);
            }

            return;
        }

        var id = node["id"]?.ToString();
        var name = node["name"]?.ToString();

        if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
        {
            items.Add(node);
        }
    }

    private NowPlayingResult BuildNowPlaying(JsonNode? root, PlaylistInfo playlistInfo)
    {
        var state = root?["state"]?.ToString() ?? "unknown";

        if (state.Equals("stopped", StringComparison.OrdinalIgnoreCase))
        {
            return BuildStoppedResult();
        }

        var time = ToInt(root?["time"]);
        var length = ToInt(root?["length"]);

        var meta = root?["information"]?["category"]?["meta"];

        var artist = Clean(meta?["artist"]?.ToString());
        var title = Clean(meta?["title"]?.ToString());
        var album = Clean(meta?["album"]?.ToString());
        var filename = Clean(meta?["filename"]?.ToString());

        var titleNoExtension = RemoveMediaFileExtension(title);
        var filenameNoExtension = RemoveMediaFileExtension(filename);

        var fallbackTitle = FirstNotEmpty(
            CombineArtistTitle(artist, titleNoExtension),
            CombineArtistTitle(artist, title),
            titleNoExtension,
            filenameNoExtension,
            title,
            filename,
            "Nothing playing"
        );

        var progressPercent = length > 0
            ? Math.Clamp((int)Math.Round((double)time / length * 100), 0, 100)
            : 0;

        var remaining = length > 0
            ? Math.Max(length - time, 0)
            : 0;

        var playlistPosition = playlistInfo.TotalItems > 0 && playlistInfo.CurrentIndex > 0
            ? $"{playlistInfo.CurrentIndex}/{playlistInfo.TotalItems}"
            : "";

        var data = new Dictionary<string, string>
        {
            ["artist"] = artist,
            ["title"] = title,
            ["title_no_ext"] = titleNoExtension,
            ["album"] = album,
            ["filename"] = filename,
            ["filename_no_ext"] = filenameNoExtension,
            ["state"] = state,
            ["time"] = FormatTime(time),
            ["length"] = FormatTime(length),
            ["remaining"] = FormatTime(remaining),
            ["progress"] = progressPercent.ToString(),
            ["playlist_index"] = playlistInfo.CurrentIndex > 0 ? playlistInfo.CurrentIndex.ToString() : "",
            ["playlist_total"] = playlistInfo.TotalItems > 0 ? playlistInfo.TotalItems.ToString() : "",
            ["playlist_position"] = playlistPosition,
            ["display_title"] = fallbackTitle
        };

        var text = ApplyFormat(txtOutputFormat.Text, data);

        if (string.IsNullOrWhiteSpace(text))
        {
            text = fallbackTitle;
        }

        var lines = text.Replace("\r\n", "\n").Split('\n', 2);
        var htmlTitle = lines.Length > 0 ? lines[0] : fallbackTitle;
        var htmlSubtitle = lines.Length > 1 ? lines[1] : "";

        var html = BuildHtml(htmlTitle, htmlSubtitle, progressPercent, state);

        return new NowPlayingResult(
            Text: text,
            Html: html,
            ConsolePreview: $"{htmlTitle} [{FormatTime(time)}/{FormatTime(length)}]",
            ShouldWrite: true,
            StatusMessage: $"Status: Writing | {htmlTitle} [{FormatTime(time)}/{FormatTime(length)}]"
        );
    }

    private string RemoveMediaFileExtension(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var trimmed = value.Trim();

        try
        {
            var extension = Path.GetExtension(trimmed);

            if (string.IsNullOrWhiteSpace(extension))
            {
                return trimmed;
            }

            var knownMediaExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".mpg", ".mpeg",
                ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".opus", ".wma",
                ".srt", ".ass", ".ssa", ".sub", ".vtt"
            };

            if (!knownMediaExtensions.Contains(extension))
            {
                return trimmed;
            }

            return Path.GetFileNameWithoutExtension(trimmed).Trim();
        }
        catch
        {
            return trimmed;
        }
    }

    private NowPlayingResult BuildStoppedResult()
    {
        var behavior = cboStoppedBehavior.SelectedItem?.ToString() ?? StoppedClearOutput;

        if (behavior == StoppedKeepLastTrack)
        {
            return new NowPlayingResult(
                Text: "",
                Html: "",
                ConsolePreview: "VLC stopped; keeping last track",
                ShouldWrite: false,
                StatusMessage: "Status: VLC stopped | Keeping last track"
            );
        }

        if (behavior == StoppedShowNothing)
        {
            var html = BuildHtml("Nothing playing", "", 0, "stopped");

            return new NowPlayingResult(
                Text: "Nothing playing",
                Html: html,
                ConsolePreview: "Nothing playing",
                ShouldWrite: true,
                StatusMessage: "Status: VLC stopped | Showing Nothing playing"
            );
        }

        return new NowPlayingResult(
            Text: "",
            Html: BuildEmptyHtml(),
            ConsolePreview: "Output cleared",
            ShouldWrite: true,
            StatusMessage: "Status: VLC stopped | Output cleared"
        );
    }

    private string ApplyFormat(string format, Dictionary<string, string> data)
    {
        var result = format.Replace("\\n", Environment.NewLine);

        foreach (var item in data)
        {
            result = result.Replace("{" + item.Key + "}", item.Value);
        }

        return result.Trim();
    }

    private string BuildHtml(string title, string subtitle, int progressPercent, string state)
    {
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeSubtitle = WebUtility.HtmlEncode(subtitle);

        var label = state.Equals("playing", StringComparison.OrdinalIgnoreCase)
            ? "NOW PLAYING"
            : state.ToUpperInvariant();

        var safeLabel = WebUtility.HtmlEncode(label);

        return $$"""
<!doctype html>
<html>
<head>
<meta charset="utf-8">
<meta http-equiv="refresh" content="1">
<style>
    body {
        margin: 0;
        background: transparent;
        font-family: Arial, Helvetica, sans-serif;
        color: white;
        overflow: hidden;
    }

    .widget {
        box-sizing: border-box;
        width: 760px;
        padding: 18px 22px;
        border-radius: 18px;
        background: rgba(0, 0, 0, 0.68);
        border: 1px solid rgba(255, 255, 255, 0.18);
    }

    .label {
        font-size: 12px;
        letter-spacing: 2px;
        opacity: 0.7;
        margin-bottom: 8px;
    }

    .title {
        font-size: 28px;
        font-weight: 700;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
    }

    .subtitle {
        margin-top: 6px;
        font-size: 16px;
        opacity: 0.82;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
    }

    .bar {
        margin-top: 14px;
        height: 6px;
        border-radius: 999px;
        background: rgba(255, 255, 255, 0.18);
        overflow: hidden;
    }

    .progress {
        width: {{progressPercent}}%;
        height: 100%;
        border-radius: 999px;
        background: rgba(255, 255, 255, 0.85);
    }
</style>
</head>
<body>
    <div class="widget">
        <div class="label">{{safeLabel}}</div>
        <div class="title">{{safeTitle}}</div>
        <div class="subtitle">{{safeSubtitle}}</div>
        <div class="bar">
            <div class="progress"></div>
        </div>
    </div>
</body>
</html>
""";
    }

    private string BuildEmptyHtml()
    {
        return """
<!doctype html>
<html>
<head>
<meta charset="utf-8">
<meta http-equiv="refresh" content="1">
<style>
    body {
        margin: 0;
        background: transparent;
        overflow: hidden;
    }
</style>
</head>
<body></body>
</html>
""";
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return;
            }

            var json = File.ReadAllText(SettingsPath, Encoding.UTF8);
            var settings = JsonSerializer.Deserialize<AppSettings>(json);

            if (settings is null)
            {
                return;
            }

            txtHost.Text = settings.Host;
            txtPort.Text = settings.Port;
            txtPassword.Text = settings.Password;
            txtOutputFolder.Text = settings.OutputFolder;
            txtRefreshInterval.Text = settings.RefreshIntervalMs.ToString();
            txtOutputFormat.Text = settings.OutputFormat;

            if (cboStoppedBehavior.Items.Contains(settings.StoppedBehavior))
            {
                cboStoppedBehavior.SelectedItem = settings.StoppedBehavior;
            }

            lblStatus.Text = "Status: Settings loaded";
        }
        catch (Exception ex)
        {
            lblStatus.Text = $"Status: Could not load settings - {ex.Message}";
        }
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);

            var settings = new AppSettings
            {
                Host = txtHost.Text,
                Port = txtPort.Text,
                Password = txtPassword.Text,
                OutputFolder = txtOutputFolder.Text,
                RefreshIntervalMs = GetRefreshInterval(),
                OutputFormat = txtOutputFormat.Text,
                StoppedBehavior = cboStoppedBehavior.SelectedItem?.ToString() ?? StoppedClearOutput
            };

            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            File.WriteAllText(SettingsPath, json, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            lblStatus.Text = $"Status: Could not save settings - {ex.Message}";
        }
    }

    private string Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        return value.Trim();
    }

    private string CombineArtistTitle(string artist, string title)
    {
        if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title))
        {
            return $"{artist} - {title}";
        }

        return "";
    }

    private string FirstNotEmpty(params string[] values)
    {
        return values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
    }

    private int ToInt(JsonNode? node)
    {
        if (node is null)
        {
            return 0;
        }

        return int.TryParse(node.ToString(), out var value) ? value : 0;
    }

    private string FormatTime(int totalSeconds)
    {
        if (totalSeconds <= 0)
        {
            return "00:00";
        }

        var timeSpan = TimeSpan.FromSeconds(totalSeconds);

        if (timeSpan.TotalHours >= 1)
        {
            return timeSpan.ToString(@"h\:mm\:ss");
        }

        return timeSpan.ToString(@"mm\:ss");
    }

    private record PlaylistInfo(int CurrentIndex, int TotalItems);

    private record NowPlayingResult(
        string Text,
        string Html,
        string ConsolePreview,
        bool ShouldWrite,
        string StatusMessage
    );

    private class AppSettings
    {
        public string Host { get; set; } = "127.0.0.1";
        public string Port { get; set; } = "8080";
        public string Password { get; set; } = "obsvlc123";
        public string OutputFolder { get; set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VLC Now Playing OBS");
        public int RefreshIntervalMs { get; set; } = 1000;
        public string OutputFormat { get; set; } =
            "{artist} - {title}\r\n{album} | {time} / {length} | {playlist_position}";
        public string StoppedBehavior { get; set; } = StoppedClearOutput;
    }
}
