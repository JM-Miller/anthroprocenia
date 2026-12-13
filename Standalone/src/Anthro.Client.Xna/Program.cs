using Anthro.Client;

try
{
    Anthro.Core.GameContent.Validate();
    string view = args.FirstOrDefault(a => a.StartsWith("--smoke-view=", StringComparison.Ordinal))?["--smoke-view=".Length..] ?? "menu";
    using var game = new AnthroGame(args.Contains("--smoke-test"), view);
    game.Run();
}
catch (Exception error)
{
    string directory = Path.GetDirectoryName(Anthro.Core.SaveGame.DefaultPath)!;
    Directory.CreateDirectory(directory);
    File.WriteAllText(Path.Combine(directory, "crash.log"), error.ToString());
    Console.Error.WriteLine(error);
    Environment.ExitCode = 1;
}
