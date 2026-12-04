namespace ListPokerApp.Services;

public interface IAppDataLocation
{
    string DirectoryPath { get; }
}

public sealed class AppDataLocation : IAppDataLocation
{
    public string DirectoryPath => FileSystem.AppDataDirectory;
}
