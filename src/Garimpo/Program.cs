using Garimpo;

var options = LaunchOptions.Parse(args);
try
{
    using var game = new GarimpoGame(options);
    game.Run();
    return game.ExitCode;
}
catch (Exception ex)
{
    string path = CrashLog.Write(options, ex);
    if (!options.AutoTest)
    {
        System.Windows.Forms.MessageBox.Show(
            "O Garimpo encontrou um erro e precisa fechar.\n\nDetalhes gravados em:\n" + path,
            "Garimpo",
            System.Windows.Forms.MessageBoxButtons.OK,
            System.Windows.Forms.MessageBoxIcon.Error);
    }

    return 1;
}
