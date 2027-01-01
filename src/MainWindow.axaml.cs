using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Diagnostics;
using System.Globalization;

namespace StillFrame;

public partial class MainWindow : Window
{
    Recording? video;
    Engine? engine;
    string? destination, output;
    CancellationTokenSource? current;
    bool closing, confirming, pendingPreview;
    long latest, displayed;
    readonly Stopwatch clock = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    internal Action<string> ShowFolder = dir =>
        Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });

    internal bool Busy => current != null;
    bool Seconds => Unit.SelectedIndex == 0;
    bool Png => Format.SelectedIndex == 1;
    int Interval => int.TryParse(Step.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
        && n is >= 1 and <= 99999 ? n : 0;

    public MainWindow()
    {
        InitializeComponent();
        var prefs = Preferences.Read();
        Step.ParsingNumberStyle = NumberStyles.None;
        Step.Value = prefs.Step;
        Unit.SelectedIndex = prefs.Seconds ? 0 : 1;
        Format.SelectedIndex = prefs.Png ? 1 : 0;
        Step.PropertyChanged += (_,e) => {
            if (e.Property == NumericUpDown.TextProperty || e.Property == NumericUpDown.ValueProperty) UpdateControls();
        };
        Unit.SelectionChanged += (_,_) => UpdateControls();
        Format.SelectionChanged += (_,_) => UpdateControls();
        Choose.Click += async (_,_) => await Pick(false);
        Replace.Click += async (_,_) => await Pick(false);
        Destination.Click += async (_,_) => await Pick(true);
        Export.Click += async (_,_) => await Run();
        Open.Click += (_,_) => OpenOutput();
        Stop.Click += (_,_) => Cancel();
        AddHandler(DragDrop.DragOverEvent, (_, e) => {
            e.DragEffects = !Busy && e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            DropZone.BorderBrush = Brushes.Aquamarine;
            e.Handled = true;
        });
        AddHandler(DragDrop.DragLeaveEvent, (_,_) => ResetDrop());
        AddHandler(DragDrop.DropEvent, async (_,e) => {
            ResetDrop();
            e.Handled = true;
            if (Busy) return;
            try
            {
                var files = e.DataTransfer.TryGetFiles()?.ToArray();
                if (files is [IStorageFile f] && f.TryGetLocalPath() is string path) await LoadVideo(path);
                else await Alert("Choose one local recording", "Drop a single video file here.");
            }
            catch (Exception ex) { await Alert("Cannot open this recording", ex.Message); }
        });
        timer.Tick += (_,_) => UpdateProgress();
        Opened += async (_,_) => {
            UpdateControls();
            try { engine ??= new Engine(); }
            catch (Exception ex) { await Alert("Video tools missing", "Install FFmpeg and FFprobe separately. Keep matching executables in the tools folder beside StillFrame, or put both on PATH.\n\n" + ex.Message); }
        };
        Closing += async (_,e) => {
            if (confirming || closing && Busy) { e.Cancel = true; return; }
            if (!Busy) return;
            e.Cancel = true;
            confirming = true;
            try
            {
                if (await Alert("Stop and close?", "Completed stills will be kept.", "Stop and close"))
                {
                    closing = true;
                    if (Busy) Cancel(); else Dispatcher.UIThread.Post(Close);
                }
            }
            finally { confirming = false; }
        };
        Closed += (_,_) => SetPreview(null,0);
        UpdateControls();
    }

    void ResetDrop() => DropZone.BorderBrush = Brush.Parse("#38424A");
    void Cancel()
    {
        if (current == null) return;
        Stop.IsEnabled = false;
        Status.Text = "Stopping… Completed stills will be kept.";
        current.Cancel();
    }

    async Task<bool> Alert(string title, string text, string? confirm = null)
    {
        var d = new Window { Title = "StillFrame", Width = 435, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, ShowInTaskbar = false };
        var actions = new StackPanel {Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 10,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right};
        var back = new Button { Content = confirm == null ? "OK" : "Cancel", IsCancel = true };
        back.Click += (_,_) => d.Close(false);
        actions.Children.Add(back);
        if (confirm != null)
        {
            var proceed = new Button { Content = confirm, Classes = { "primary" } };
            proceed.Click += (_,_) => d.Close(true);
            actions.Children.Add(proceed);
        }
        d.Content = new StackPanel { Margin = new Thickness(22), Spacing = 16, Children = {
            new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
            new ScrollViewer { MaxHeight=230, Content = new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap } },
            actions }};
        return await d.ShowDialog<bool>(this);
    }

    async Task Pick(bool folder)
    {
        if (Busy) return;
        try
        {
            if (folder)
            {
                var result = await StorageProvider.OpenFolderPickerAsync(new() {Title="Save a new folder in"});
                if (result.FirstOrDefault()?.TryGetLocalPath() is string path)
                {
                    destination = path;
                    Location.Text = path;
                    ToolTip.SetTip(Location, path);
                }
                return;
            }
            var files = await StorageProvider.OpenFilePickerAsync(new() {
                Title = "Choose video", AllowMultiple = false, FileTypeFilter = [
                    new FilePickerFileType("Video") { Patterns=["*.mkv","*.mp4","*.mov","*.webm","*.m4v","*.avi","*.ts","*.m2ts","*.mpg","*.mpeg","*.flv"] },
                    FilePickerFileTypes.All ] });
            if (files.FirstOrDefault()?.TryGetLocalPath() is string file) await LoadVideo(file);
        }
        catch (Exception ex) { await Alert("Cannot open selection", ex.Message); }
    }

    void UpdateControls()
    {
        bool ready = video != null;
        Empty.IsVisible = !ready;
        VideoPanel.IsVisible = ready;
        Choose.IsEnabled = Replace.IsEnabled = Settings.IsEnabled = !Busy;
        Export.IsEnabled = ready && !Busy && Interval != 0;
        Stop.IsEnabled = Busy && !current!.IsCancellationRequested;
        Open.IsEnabled = output != null;
        long n = Interval == 0 ? 0 : video?.Estimate(Interval,Seconds) ?? 0;
        Estimate.Text = Interval == 0 ? "Enter a whole number from 1 to 99999." :
            n > 0 ? $"About {n:N0} stills" : !Seconds && Interval == 1 ? "Every frame" :
            ready ? "Image count unknown" : "Starts with the first frame";
    }

    void Finish()
    {
        current?.Dispose();
        current = null;
        UpdateControls();
        if (closing) Dispatcher.UIThread.Post(Close);
    }

    void ClearOutput()
    {
        output = null;
        latest = displayed = 0;
        SetPreview(null,0);
        Bar.Value = 0;
        Percent.Text = "";
    }

    internal async Task LoadVideo(string path)
    {
        if (Busy) return;
        current = new();
        var token = current.Token;
        ClearOutput();
        video = null;
        Status.Text = DropTitle.Text = "Reading recording…";
        Bar.IsIndeterminate = true;
        UpdateControls();
        try
        {
            path = Path.GetFullPath(path);
            if (!File.Exists(path)) throw new IOException("Choose a video saved on this computer.");
            engine ??= new Engine();
            video = await Task.Run(() => engine.Inspect(path, token),token);
            FileTitle.Text = Path.GetFileName(path);
            ToolTip.SetTip(FileTitle,path);
            Metadata.Text = $"{video.Width} × {video.Height}" +
                (video.Rate > 0 ? $"   ·   {video.Rate:0.##} fps" : "") +
                (video.Duration > 0 ? $"   ·   {Time(video.Duration)}" : "");
            Status.Text = "Ready to export.";
        }
        catch (OperationCanceledException) { Status.Text = "Stopped. Choose a video to try again."; }
        catch (Exception ex)
        {
            Status.Text = "Could not read this video. Choose another recording.";
            await Alert("Cannot read recording", "Check that the file is local and playable.\n\n" + ex.Message);
        }
        finally
        {
            DropTitle.Text = "Drop a recording here";
            Bar.IsIndeterminate = false;
            Finish();
        }
    }

    static string Time(double s) => $"{(long)s/3600:00}:{(long)s/60%60:00}:{(long)s%60:00}";
    void OpenOutput()
    {
        if (output == null) return;
        try { ShowFolder(output); }
        catch { Status.Text = "Saved folder: " + output; ToolTip.SetTip(Status,output); }
    }

    void SetPreview(Bitmap? image,long count)
    {
        var old = Preview.Source as Bitmap;
        Preview.Source = image;
        old?.Dispose();
        PreviewTag.IsVisible = image != null;
        Waiting.IsVisible = image == null;
        if (image != null) { displayed = count; FrameLabel.Text = $"Latest saved still   ·   {count:N0}"; }
    }

    async Task RefreshPreview(long count)
    {
        if (output == null || count <= displayed || pendingPreview) return;
        var dir = output;
        var ext = Png ? "png" : "jpg";
        pendingPreview = true;
        try
        {
            var image = await Task.Run(() => {
                using var stream = File.OpenRead(Path.Combine(dir,$"Still-{count-1:D8}.{ext}"));
                return Bitmap.DecodeToWidth(stream, 1050);
            });
            if (dir == output && IsVisible && count > displayed) SetPreview(image, count);
            else image.Dispose();
        }
        catch (Exception) { /* A preview must never interrupt a completed export. */ }
        finally { pendingPreview = false; }
    }

    long expected;
    Task previewTask = Task.CompletedTask;
    void UpdateProgress()
    {
        if (current?.IsCancellationRequested != false) return;
        long n = Interlocked.Read(ref latest);
        double t = clock.Elapsed.TotalSeconds;
        if (expected > 0)
        {
            Bar.Value = Math.Min(99,100d*n/expected);
            Percent.Text = $"{Bar.Value:0}%";
        }
        Status.Text = $"{n:N0} saved" + (expected > 0 ? $" of about {expected:N0}" : "") +
            $"   ·   {Time(t)} elapsed" + (n >= 5 && t >= 5 && expected > n ? $"   ·   About {Time(t*(expected-n)/n)} left" : "");
        if (previewTask.IsCompleted) previewTask = RefreshPreview(n);
    }

    internal async Task Run()
    {
        if (Busy || video == null || engine == null || Interval == 0) return;
        var o = new Options(video.Path,destination ?? Path.GetDirectoryName(video.Path)!,Interval,Seconds,Png);
        expected = video.Estimate(o.Step,o.Seconds);
        if (expected <= 0 || expected >= 10000 || !Seconds && Interval == 1)
        {
            var howMany = expected > 0 ? $"about {expected:N0} images" : "an unknown number of images";
            if (!await Alert("Check your interval", $"This will save {howMany} and may use significant disk space.", "Export stills")) return;
        }
        current = new();
        var token = current.Token;
        ClearOutput();
        UpdateControls();
        Status.Text = "Starting export…";
        Bar.IsIndeterminate = expected <= 0;
        try
        {
            if (!File.Exists(o.Source)) throw new IOException("Recording unavailable. Choose the video again.");
            if (Engine.TooLittleSpace(o.Parent)) throw new IOException("Less than 1 GiB free. Choose another destination.");
            output = OutputNaming.Create(o);
            Open.IsEnabled = true;
            bool remembered = new Preferences(o.Step,o.Seconds,o.Png).Save();
            clock.Restart();
            timer.Start();
            var count = await Task.Run(() => engine.Export(o,output,n=>Interlocked.Exchange(ref latest,n),token),token);
            timer.Stop();
            await previewTask;
            await RefreshPreview(count);
            Bar.Value = 100;
            Percent.Text = "100%";
            Status.Text = $"Saved {count:N0} {(count==1 ? "still" : "stills")}." +
                (remembered ? "" : " Could not save preferences.");
            if (!closing && !confirming) OpenOutput();
        }
        catch (OperationCanceledException) { Status.Text = "Stopped. Completed stills were kept."; Percent.Text=""; }
        catch (Exception ex)
        {
            timer.Stop();
            Status.Text = "Export stopped. Any completed stills were kept.";
            if (!closing) await Alert("Cannot finish export", ex.Message);
        }
        finally
        {
            timer.Stop();
            clock.Stop();
            Bar.IsIndeterminate = false;
            Finish();
        }
    }
}
