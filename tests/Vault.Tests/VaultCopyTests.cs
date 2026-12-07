using Vault.Core;
using Vault.Core.Crypto;
using Vault.Core.Model;
using Vault.Core.Storage;

namespace Vault.Tests;

public class VaultCopyTests
{
    private const string Pass = "frase do cofre do pendrive";

    private static byte[] MakeVault(string path)
    {
        var keyfile = SecureRandom.Bytes(32);
        var (session, _) = VaultSession.Create(Pass, keyfile, TestHelpers.FastKdf);
        session.Entries.Add(new Entry { Title = "Banco", Password = "segredo" });
        File.WriteAllBytes(path, session.Save());
        return keyfile;
    }

    [Fact]
    public void CopyVerified_CopiesBytes_KeepsOriginal_AndOpensWithSameCredentials()
    {
        using var temp = new TempDir();
        var keyfile = MakeVault(temp.File("pendrive.vault"));
        var original = File.ReadAllBytes(temp.File("pendrive.vault"));

        VaultStorage.CopyVerified(temp.File("pendrive.vault"), temp.File("pc.vault"));

        Assert.Equal(original, File.ReadAllBytes(temp.File("pc.vault")));
        Assert.Equal(original, File.ReadAllBytes(temp.File("pendrive.vault")));
        Assert.False(File.Exists(temp.File("pc.vault.tmp")));
        using var session = VaultSession.Open(File.ReadAllBytes(temp.File("pc.vault")), Pass, keyfile);
        Assert.Single(session.Entries);
    }

    [Fact]
    public void CopyVerified_NeverOverwrites()
    {
        using var temp = new TempDir();
        MakeVault(temp.File("a.vault"));
        File.WriteAllText(temp.File("b.vault"), "cofre que ja existia");

        Assert.Throws<IOException>(() => VaultStorage.CopyVerified(temp.File("a.vault"), temp.File("b.vault")));

        Assert.Equal("cofre que ja existia", File.ReadAllText(temp.File("b.vault")));
    }

    [Fact]
    public void CopyVerified_SameFile_Throws_AndKeepsIt()
    {
        using var temp = new TempDir();
        MakeVault(temp.File("a.vault"));
        var original = File.ReadAllBytes(temp.File("a.vault"));

        Assert.Throws<IOException>(() => VaultStorage.CopyVerified(temp.File("a.vault"), temp.File("A.VAULT")));

        Assert.Equal(original, File.ReadAllBytes(temp.File("a.vault")));
    }

    [Fact]
    public void CopyVerified_NotAVault_CopiesNothing()
    {
        using var temp = new TempDir();
        File.WriteAllText(temp.File("foto.vault"), "isto nao e um cofre");

        Assert.Throws<CorruptVaultException>(() => VaultStorage.CopyVerified(temp.File("foto.vault"), temp.File("pc.vault")));

        Assert.False(File.Exists(temp.File("pc.vault")));
    }

    [Fact]
    public void CopyVerified_TooLarge_CopiesNothing()
    {
        using var temp = new TempDir();
        using (var stream = File.Create(temp.File("grande.vault")))
            stream.SetLength(64L * 1024 * 1024 + 1);

        Assert.Throws<CorruptVaultException>(() => VaultStorage.CopyVerified(temp.File("grande.vault"), temp.File("pc.vault")));

        Assert.False(File.Exists(temp.File("pc.vault")));
    }

    [Fact]
    public void CopyVerified_FailureWhileWriting_LeavesNoDestination()
    {
        using var temp = new TempDir();
        MakeVault(temp.File("a.vault"));
        Directory.CreateDirectory(temp.File("pc.vault.tmp"));

        Assert.ThrowsAny<Exception>(() => VaultStorage.CopyVerified(temp.File("a.vault"), temp.File("pc.vault")));

        Assert.False(File.Exists(temp.File("pc.vault")));
    }
}
