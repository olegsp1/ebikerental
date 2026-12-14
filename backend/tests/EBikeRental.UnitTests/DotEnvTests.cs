using EBikeRental.Infrastructure.Configuration;

namespace EBikeRental.UnitTests;

public sealed class DotEnvTests
{
    [Fact]
    public void Parse_ReadsValuesAndSkipsCommentsAndEmptyValues()
    {
        var values = DotEnv.Parse(
        [
            "# comment",
            "",
            "Podpislon__ApiKey=secret-key",
            "Auth__Phone__TestCode=1234",
            "export Storage__Documents__RootPath=uploads/documents",
            "Auth__Jwt__SigningKey=",
            "QUOTED=\"quoted value\"",
            "SINGLE='single value'",
            "MALFORMED",
            "=novalue"
        ]);

        Assert.Equal("secret-key", values["Podpislon__ApiKey"]);
        Assert.Equal("1234", values["Auth__Phone__TestCode"]);
        Assert.Equal("uploads/documents", values["Storage__Documents__RootPath"]);
        Assert.Equal("quoted value", values["QUOTED"]);
        Assert.Equal("single value", values["SINGLE"]);
        Assert.False(values.ContainsKey("Auth__Jwt__SigningKey"));
        Assert.False(values.ContainsKey("MALFORMED"));
        Assert.False(values.ContainsKey(""));
    }

    [Fact]
    public void FindFile_WalksUpToRepositoryRoot()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "ebikerental-dotenv-tests",
            Guid.NewGuid().ToString("N"));
        var nested = Path.Combine(root, "backend", "src", "Api");
        Directory.CreateDirectory(nested);
        var envPath = Path.Combine(root, ".env");
        File.WriteAllText(envPath, "Podpislon__ApiKey=secret-key\n");

        try
        {
            var found = DotEnv.FindFile(nested);

            Assert.Equal(envPath, found);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
