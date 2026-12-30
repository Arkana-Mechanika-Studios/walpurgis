using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// What is done when something in the Workshop goes wrong that no page expected. The mod open is put aside first, with the changes not
/// saved (<see cref="PutAsideCopy"/>); then a small window says in words what happened and where the copy is, and the modder goes on or
/// closes the Workshop. The start page offers the copy until it is taken or put away. Nothing is written into the mod, and nothing is sent
/// anywhere.
/// </summary>
/// <remarks>
/// A fault in here is not handled again: the program ends then, as it would have without all this. So does a fault that comes again and again
/// while the window stands (a page that cannot be drawn), after <see cref="MostWhileShown"/> times.
/// </remarks>
// Not in the original: the Workshop.
internal sealed class LastHandler
{
    /// <summary>How many more faults are let pass while the window about the first one stands.</summary>
    public const int MostWhileShown = 50;

    /// <summary>
    /// While the window stands the mod is put aside again at a further fault, when it was changed since, at most this often.
    /// </summary>
    public static readonly TimeSpan CopyAgainAfter = TimeSpan.FromSeconds(5);

    private readonly WorkshopWindow _window;
    private bool _handling;
    private int _while;

    // the copy made at the fault the window tells of; when the last one was made, and what was held then
    private PutAsideCopy? _first;
    private DateTime _copiedAt;
    private RecordsProject.RecordsState? _copied;

    // telling of a fault failed: the program ends
    private bool _ending;

    /// <summary>
    /// The handler of a Workshop's window. It listens once <see cref="Listen"/> is called (a test calls <see cref="Met"/>).
    /// </summary>
    public LastHandler(WorkshopWindow window) => _window = window;

    /// <summary>The window that tells of a fault, while it stands.</summary>
    public FaultWindow? Shown { get; private set; }

    /// <summary>The copy made at the last fault, or null: there was nothing unsaved, or it could not be made.</summary>
    public PutAsideCopy? Copy { get; private set; }

    /// <summary>The time (a test: another).</summary>
    internal Func<DateTime> Now { get; set; } = () => DateTime.Now;

    /// <summary>How the window that tells of a fault is shown (a test: where that goes wrong too).</summary>
    internal Action<FaultWindow> Tell { get; set; } = window => window.Show();

    /// <summary>Listens for what goes wrong in the program from now on.</summary>
    public void Listen()
    {
        Dispatcher.UIThread.UnhandledException += InTheWindows;
        AppDomain.CurrentDomain.UnhandledException += Elsewhere;
    }

    /// <summary>Listens no more (the tests).</summary>
    internal void Leave()
    {
        Dispatcher.UIThread.UnhandledException -= InTheWindows;
        AppDomain.CurrentDomain.UnhandledException -= Elsewhere;
    }

    private void InTheWindows(object sender, DispatcherUnhandledExceptionEventArgs e) => e.Handled |= Met(e.Exception);

    // beside the windows' own thread nothing can be gone on with: the program ends after this, and the copy is offered at the next start
    private void Elsewhere(object sender, UnhandledExceptionEventArgs e)
    {
        if (!_handling && !_ending && e.ExceptionObject is Exception fault)
        {
            _handling = true;
            if (Shown is null)
            {
                PutAside(fault);
            }
            else
            {
                PutAsideAgain(fault, atOnce: true);
            }
        }
    }

    /// <summary>Something went wrong. Returns whether the Workshop can go on; false: the program is to end.</summary>
    public bool Met(Exception fault)
    {
        if (_handling || _ending)
        {
            return false;
        }
        if (Shown is not null)
        {
            var goesOn = ++_while <= MostWhileShown;
            _handling = true;
            try
            {
                // (the last one before the program ends: whatever was done since)
                PutAsideAgain(fault, atOnce: !goesOn);
            }
            finally
            {
                _handling = false;
            }
            return goesOn;
        }
        _handling = true;
        try
        {
            var words = PutAside(fault);
            _while = 0;
            var window = new FaultWindow(words, Report(fault), Copy, Close);
            window.Closed += (_, _) => Shown = null;
            Tell(window);
            Shown = window;
            return true;
        }
        catch (Exception)
        {
            // whatever it was: no second try
            _ending = true;
            return false;
        }
        finally
        {
            _handling = false;
        }
    }

    // puts the work aside, and says in words how it stands with it
    private string PutAside(Exception fault)
    {
        Copy = _first = null;
        var pack = _window.SavePackAtFault();
        if (_window.ShellForTests is not { Project: { } project } shell)
        {
            return pack.Length > 0 ? pack : "No mod was open: nothing of yours is lost.";
        }
        return pack.Length > 0 ? pack + " " + PutAside(fault, shell, project) : PutAside(fault, shell, project);
    }

    private string PutAside(Exception fault, ModShell shell, RecordsProject project)
    {
        try
        {
            shell.KeepTyped();
        }
        catch (Exception)
        {
            // the word being typed may be what went wrong: the mod is put aside without it
        }
        var name = NameOf(project);
        try
        {
            if (!project.Dirty)
            {
                return $"All your changes to {name} were saved: nothing is lost.";
            }
            Copy = _first = Make(project, name, fault);
            return $"Your changes to {name} that were not saved were put aside first, in a copy of the mod. The mod's own files were not touched.";
        }
        catch (Exception why)
        {
            return $"Your changes to {name} that are not saved could not be put aside ({PutAsideCopy.WithoutUser(why.Message.TrimEnd('.'))}). Choose Go on, and save at once.";
        }
    }

    private PutAsideCopy Make(RecordsProject project, string name, Exception fault)
    {
        _copiedAt = Now();
        var copy = PutAsideCopy.Make(project, name, Report(fault), _copiedAt);
        _copied = project.Current();
        return copy;
    }

    // a further fault while the window stands: what was done since the last copy is put aside too, in one that takes its place. The first
    // copy, which the window names, stays, but it is the newest that is offered
    private void PutAsideAgain(Exception fault, bool atOnce)
    {
        try
        {
            if (_window.ShellForTests?.Project is not { } project || !atOnce && Now() - _copiedAt < CopyAgainAfter
                || !project.Dirty || _copied is { } last && Copy is not null && project.Current().SameAs(last))
            {
                return;
            }
            var before = Copy;
            Copy = Make(project, NameOf(project), fault);
            if (before is not null && before == _first)
            {
                before.Settle();
            }
            else
            {
                before?.Delete();
            }
        }
        catch (Exception)
        {
            // the copies there are stay, and it is tried again at the next one
        }
    }

    private static string NameOf(RecordsProject project)
    {
        try
        {
            return project.About.Name;
        }
        catch (Exception)
        {
            return project.Id;
        }
    }

    // what happened, for one who can read it: the program's version and the fault with the way to it
    private static string Report(Exception fault) =>
        string.Create(CultureInfo.InvariantCulture, $"{Darklands.Platform.ProgramNames.Workshop} {Text.WorkshopVersion.Current}, {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n\n{PutAsideCopy.WithoutUser(fault.ToString())}\n");

    // closes the Workshop without a question: what was not saved is in the copy
    private static void Close()
    {
        try
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Shutdown(1);
            }
        }
        catch (Exception)
        {
            // a window that cannot even be closed
            Environment.Exit(1);
        }
    }
}

/// <summary>Tells of a fault: what became of the work, where the copy is, and what happened; with Go on and Close the Workshop.</summary>
// Not in the original: the Workshop.
internal sealed class FaultWindow : Window
{
    /// <summary>What it says of the modder's work.</summary>
    public string Said { get; }

    public FaultWindow(string said, string happened, PutAsideCopy? copy, Action closeWorkshop)
    {
        Said = said;
        Title = "Something went wrong";
        Width = 600;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = WorkshopTheme.Brush(WorkshopTheme.Raised);
        FontFamily = WorkshopTheme.UiFont;
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(22, 18) };
        body.Children.Add(new TextBlock { Text = "Something went wrong in the Workshop", FontSize = 18, FontWeight = FontWeight.SemiBold });
        body.Children.Add(Words("It met a mistake of its own, and could not finish what you asked for last. " + said, 13.5));
        if (copy is not null)
        {
            var where = new SelectableTextBlock { Text = PutAsideCopy.WithoutUser(copy.Folder), FontFamily = Mono, FontSize = 12, TextWrapping = TextWrapping.Wrap };
            body.Children.Add(where);
            body.Children.Add(Words("If you go on, look whether all is as you want it, and save. If you close, the next start of the Workshop offers you the copy.", 13));
        }
        var details = new TextBox
        {
            Text = happened, IsReadOnly = true, AcceptsReturn = true, FontFamily = Mono, FontSize = 11.5, MaxHeight = 220, TextWrapping = TextWrapping.NoWrap,
        };
        var copied = WorkshopTheme.Outline(new TextBlock { Text = "Copy it" });
        copied.HorizontalAlignment = HorizontalAlignment.Left;
        copied.Click += (_, _) => _ = Clipboard?.SetTextAsync(happened);
        body.Children.Add(new Expander
        {
            Header = "What happened, for a report", HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 8, Children = { Words("Nothing is sent by itself. You may copy this into a report of the problem.", 12.5, WorkshopTheme.Muted), details, copied },
            },
        });
        var go = WorkshopTheme.Primary(new TextBlock { Text = "Go on" });
        go.IsDefault = go.IsCancel = true;
        go.Click += (_, _) => Close();
        var leave = WorkshopTheme.Outline(new TextBlock { Text = "Close the Workshop" });
        leave.Click += (_, _) =>
        {
            Close();
            closeWorkshop();
        };
        body.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0), Children = { go, leave },
        });
        Content = body;
    }
}
