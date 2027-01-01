using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StillFrame;
using System.Diagnostics;
using System.Security.Cryptography;

var root = Directory.CreateTempSubdirectory("StillFrame GUI tests ").FullName;
Console.WriteLine(root);
Preferences.SettingsPath = Path.Combine(root,"prefs.json");
var status = 1;
var sample = args.Length > 0 ? Path.GetFullPath(args[0]) : null;
AppBuilder.Configure<App>().WithInterFont().UseSkia()
 .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
 .AfterSetup(_=>Dispatcher.UIThread.Post(async () => {
    var lifetime = (IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
    try
    {
        var w = (MainWindow)lifetime.MainWindow!;
        void Check(bool ok,string text)
        {
            if (!ok) throw new Exception(text+" failed: "+w.Status.Text);
            Console.WriteLine("PASS "+text);
        }
        void Shot(string name)
        {
            using var shot=w.CaptureRenderedFrame()!;
            shot.Save(Path.Combine(root,name+".png"));
        }
        void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Until(Func<bool> done)
        {
            for(int i=0; i<400 && !done(); i++) await Task.Delay(50);
            if (!done()) throw new TimeoutException(w.Status.Text);
        }
        async Task Dialog(string button)
        {
            await Until(()=>lifetime.Windows.Count>1);
            var panel = (StackPanel)lifetime.Windows.Last().Content!;
            var buttons = (StackPanel)panel.Children.Last();
            Click(buttons.Children.OfType<Button>().Single(b=>(string?)b.Content==button));
        }
        await Task.Delay(1300);
        Check(w.IsVisible && !w.Export.IsEnabled && w.Choose.IsEnabled && w.Step.Value==5,"empty no-argument launch");
        Shot("Startup");
        w.Step.Value=99999;
        await Task.Delay(100);
        Check(w.Step.Text=="99999","five-digit interval");
        w.Step.Value=5;
        string? opened = null;
        w.ShowFolder = dir=>opened=dir;
        void Generate(string path,string rate)
        {
            var psi = new ProcessStartInfo("ffmpeg"){UseShellExecute=false};
            foreach(var a in new[]{"-loglevel","error","-f","lavfi","-i",rate,"-c:v","libx264","-preset","ultrafast",path}) psi.ArgumentList.Add(a);
            using var p=Process.Start(psi)!;
            p.WaitForExit();
            if (p.ExitCode!=0) throw new Exception("Fixture generation failed");
        }
        string video=Path.Combine(root,"My game 100% é.mkv");
        Generate(video,"testsrc2=size=320x180:rate=60:duration=11");
        var hash=SHA256.HashData(File.ReadAllBytes(video));
        await w.LoadVideo(video);
        Check(w.Export.IsEnabled && w.Estimate.Text=="About 3 stills","read 11s MKV, count");
        Click(w.Export);
        await Until(()=>!w.Busy);
        string first=Path.Combine(root,"My game 100% é - Stills 5s JPG");
        Check(first==opened && Directory.GetFiles(first).Length==3 && w.Preview.Source!=null && w.Bar.Value==100,"JPG preview and completion folder");
        await w.Run();
        Check(opened==first+" (2)" && Directory.GetFiles(first).Length==3,"repeat collision");
        w.Step.Value=24;
        w.Unit.SelectedIndex=1;
        w.Format.SelectedIndex=1;
        await w.Run();
        Check(Directory.GetFiles(opened!).Select(Path.GetFileName).Order().SequenceEqual(
            Enumerable.Range(0,28).Select(n=>$"Still-{n:D8}.png")),"28 consecutive PNGs");
        Check(Preferences.Read()==new Preferences(24,false,true),"saved settings");
        Check(hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(video))),"original preserved");
        if (sample!=null)
        {
            string clip=Path.Combine(root,"Gameplay.mp4");
            File.Copy(sample,clip);
            await w.LoadVideo(clip);
            w.Step.Value=1;
            w.Unit.SelectedIndex=0;
            w.Format.SelectedIndex=0;
            await w.Run();
            await Task.Delay(350);
            Shot("Complete");
            Check(w.Preview.Source!=null,"gameplay preview");
        }
        // A VFR source with three ordinary frames, then a 20 second gap.
        // Old seconds filter emitted five images by catching up across empty buckets.
        string gap = Path.Combine(root, "Timestamp gap.mkv");
        var gapStart = new ProcessStartInfo("ffmpeg") { UseShellExecute=false };
        foreach (var a in new[] {"-loglevel","error","-f","lavfi","-i",
            "testsrc2=size=320x180:rate=10:duration=1",
            "-vf",@"setpts=PTS+gte(N\,3)*20/TB","-fps_mode","passthrough",
            "-c:v","libx264","-preset","ultrafast",gap}) gapStart.ArgumentList.Add(a);
        using (var p = Process.Start(gapStart)!) { await p.WaitForExitAsync(); if(p.ExitCode!=0) throw new Exception("Gap fixture generation failed"); }
        await w.LoadVideo(gap);
        w.Step.Value=5;
        w.Unit.SelectedIndex=0;
        w.Format.SelectedIndex=1;
        await w.Run();
        Check(Directory.GetFiles(opened!).Select(Path.GetFileName).Order().SequenceEqual(
            new[]{"Still-00000000.png","Still-00000001.png"}),"VFR gap: one still per occupied interval");
        string longer=Path.Combine(root,"Long run.mkv");
        Generate(longer,"testsrc2=size=1280x720:rate=30:duration=35");
        await w.LoadVideo(longer);
        w.Step.Value=1;
        w.Unit.SelectedIndex=1;
        w.Format.SelectedIndex=1;
        Click(w.Export);
        await Dialog("Cancel");
        await Task.Delay(150);
        Check(!w.Busy && !w.Open.IsEnabled,"every-frame guard");
        Click(w.Export);
        await Dialog("Export stills");
        await Until(()=>w.Preview.Source!=null && w.Bar.Value>0);
        Check(w.Stop.IsEnabled && !w.Settings.IsEnabled && w.Open.IsEnabled && !w.Export.IsEnabled,"live preview, progress and locked settings");
        Click(w.Open);
        Shot("Progress");
        Click(w.Stop);
        await Until(()=>!w.Busy);
        var saved=Directory.GetFiles(opened!);
        Check(saved.Length is >0 and <1050 && saved.All(f=>f.EndsWith(".png")) && w.Status.Text!.StartsWith("Stopped"),"Stop retains completed images only");
        var damaged=Path.Combine(root,"broken.mkv");
        File.WriteAllText(damaged,"bad");
        var loading=w.LoadVideo(damaged);
        await Dialog("OK");
        await loading;
        Check(!w.Export.IsEnabled && w.Choose.IsEnabled,"damaged input recovery");
        var again = new MainWindow();
        again.Show();
        await Task.Delay(250);
        Check(again.Step.Value==1 && again.Format.SelectedIndex==1 && again.Unit.SelectedIndex==1,"preferences restored in fresh window");
        again.Close();
        Check(w.IsVisible,"main window stays open");
        status=0;
    }
    catch(Exception e) {Console.Error.WriteLine(e);}
    finally {lifetime.Shutdown(status);}
 })).StartWithClassicDesktopLifetime([]);
return status;
