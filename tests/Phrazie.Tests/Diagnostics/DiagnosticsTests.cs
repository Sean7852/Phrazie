using Phrazie.Desktop.Diagnostics;

namespace Phrazie.Tests.Diagnostics;

public class AvaloniaLogSinkTests
{
    [Fact]
    public void Placeholders_are_filled_in_order()
    {
        var (text, ex) = AvaloniaLogSink.Format("Could not bind {Property} on {Target}", ["Width", "Button"]);
        Assert.Equal("Could not bind Width on Button", text);
        Assert.Null(ex);
    }

    [Fact]
    public void Null_values_print_as_null()
    {
        Assert.Equal("value is null", AvaloniaLogSink.Format("value is {Value}", [null]).Text);
    }

    [Fact]
    public void Extra_values_are_ignored_and_missing_ones_leave_placeholders()
    {
        Assert.Equal("a",       AvaloniaLogSink.Format("{A}", ["a", "b"]).Text);
        Assert.Equal("a {B}",   AvaloniaLogSink.Format("{A} {B}", ["a"]).Text);
    }

    [Fact]
    public void Braces_inside_a_value_are_not_treated_as_placeholders()
    {
        Assert.Equal("x={1} y=2", AvaloniaLogSink.Format("x={X} y={Y}", ["{1}", "2"]).Text);
    }

    [Fact]
    public void First_exception_value_is_returned()
    {
        var boom = new InvalidOperationException("boom");
        var (_, ex) = AvaloniaLogSink.Format("{Error} then {Other}", [boom, new Exception("second")]);
        Assert.Same(boom, ex);
    }
}

public sealed class LogPruneTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phrazie-tests-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private void CreateFile(string name, int ageMinutes)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, name);
        File.SetCreationTimeUtc(path, DateTime.UtcNow.AddMinutes(-ageMinutes));
    }

    [Fact]
    public void Keeps_only_the_newest_files_matching_the_pattern()
    {
        for (int i = 0; i < 5; i++) CreateFile($"phrazie-{i}.log", ageMinutes: i); // phrazie-0 is newest
        CreateFile("hang-1.dmp", ageMinutes: 100);

        Log.Prune(_dir, "phrazie-*.log", keep: 2);

        var left = Directory.GetFiles(_dir).Select(f => Path.GetFileName(f)!).Order().ToArray();
        Assert.Equal(["hang-1.dmp", "phrazie-0.log", "phrazie-1.log"], left);
    }

    [Fact]
    public void Missing_directory_does_not_throw()
    {
        Log.Prune(Path.Combine(_dir, "does-not-exist"), "*.log", keep: 1);
    }
}
