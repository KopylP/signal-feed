namespace PostAgent.TestKit;

// Reads a file from TestFiles/ (copied next to the test assembly), such as a recorded API answer.
public static class TestFiles
{
    public static string Read(string relativePath)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestFiles", relativePath);
        return File.Exists(path)
            ? File.ReadAllText(path)
            : throw new FileNotFoundException($"Test file TestFiles/{relativePath} was not found next to the test assembly.", path);
    }
}
