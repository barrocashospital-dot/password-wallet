using System.Security.Cryptography;
using Vault.Core;
using Vault.Core.Crypto;
using Vault.Core.Keyslots;
using Vault.Core.Model;
using Vault.Core.Storage;

namespace Vault.Tests;

public class KeyRotationTests
{
    private const string Pass = "frase atual bem longa";
    private const string NewPass = "frase nova ainda mais longa";

    private static (VaultSession Session, byte[] Keyfile, string Recovery) NewVault()
    {
        var keyfile = SecureRandom.Bytes(32);
        var (session, recovery) = VaultSession.Create(Pass, keyfile, TestHelpers.FastKdf);
        session.Entries.Add(new Entry { Title = "Banco", Password = "segredo" });
        return (session, keyfile, recovery);
    }

    private static byte[] Rotate(VaultSession session, byte[] keyfile, byte[] newKeyfile, out string recovery)
    {
        byte[]? saved = null;
        recovery = session.RotateMasterKey(Pass, keyfile, NewPass, newKeyfile, bytes => saved = bytes, TestHelpers.FastKdf);
        return saved!;
    }

    [Fact]
    public void Rotate_NewCredentialsOpen_OldOnesFail()
    {
        var (session, keyfile, _) = NewVault();
        var newKeyfile = SecureRandom.Bytes(32);

        var file = Rotate(session, keyfile, newKeyfile, out _);

        using var reopened = VaultSession.Open(file, NewPass, newKeyfile);
        Assert.Single(reopened.Entries);
        Assert.Throws<WrongCredentialsException>(() => VaultSession.Open(file, Pass, keyfile));
    }

    [Fact]
    public void Rotate_OldCopyAndOldCredentials_CannotReadNewFile()
    {
        var (session, keyfile, _) = NewVault();
        var oldCopy = session.Save();

        var file = Rotate(session, keyfile, SecureRandom.Bytes(32), out _);

        var oldSlot = VaultFile.Parse(oldCopy).Slots.First(s => s.Type == KeySlots.PassphraseType);
        var oldMasterKey = KeySlots.OpenPassphraseSlot(oldSlot, Pass, keyfile);
        var data = VaultFile.Parse(file).Data;
        Assert.ThrowsAny<CryptographicException>(() =>
            AesGcmCipher.Decrypt(oldMasterKey, new SealedBox(data.Nonce, data.Ciphertext), FormatInfo.Aad("data")));
    }

    [Fact]
    public void Rotate_ReplacesRecoveryKey()
    {
        var (session, keyfile, oldRecovery) = NewVault();

        var file = Rotate(session, keyfile, SecureRandom.Bytes(32), out var newRecovery);

        Assert.NotEqual(oldRecovery, newRecovery);
        using var reopened = VaultSession.OpenWithRecovery(file, newRecovery);
        Assert.Throws<WrongCredentialsException>(() => VaultSession.OpenWithRecovery(file, oldRecovery));
    }

    [Fact]
    public void Rotate_RemovesBackupKeyfiles()
    {
        var (session, keyfile, _) = NewVault();
        var backup = SecureRandom.Bytes(32);
        session.AddBackupKeyfile(Pass, keyfile, backup, _ => { }, TestHelpers.FastKdf);

        var file = Rotate(session, keyfile, SecureRandom.Bytes(32), out _);

        Assert.Equal(1, session.KeyfileCount);
        Assert.Throws<WrongCredentialsException>(() => VaultSession.Open(file, NewPass, backup));
    }

    [Fact]
    public void Rotate_WithSameCredentials_Works()
    {
        var (session, keyfile, oldRecovery) = NewVault();
        byte[]? saved = null;

        var recovery = session.RotateMasterKey(Pass, keyfile, Pass, keyfile, bytes => saved = bytes, TestHelpers.FastKdf);

        using var reopened = VaultSession.Open(saved!, Pass, keyfile);
        Assert.NotEqual(oldRecovery, recovery);
    }

    [Fact]
    public void Rotate_WrongCurrentCredentials_Throws_AndChangesNothing()
    {
        var (session, keyfile, recovery) = NewVault();

        Assert.Throws<WrongCredentialsException>(() => session.RotateMasterKey(
            "frase errada qualquer", keyfile, NewPass, keyfile, _ => { }, TestHelpers.FastKdf));

        var file = session.Save();
        using var viaPass = VaultSession.Open(file, Pass, keyfile);
        using var viaRecovery = VaultSession.OpenWithRecovery(file, recovery);
    }

    [Fact]
    public void Rotate_FailedSave_KeepsOldCredentialsAndRecoveryKey()
    {
        var (session, keyfile, recovery) = NewVault();
        var newKeyfile = SecureRandom.Bytes(32);

        Assert.Throws<IOException>(() => session.RotateMasterKey(
            Pass, keyfile, NewPass, newKeyfile, _ => throw new IOException("pendrive removido"), TestHelpers.FastKdf));

        var file = session.Save();
        using var viaPass = VaultSession.Open(file, Pass, keyfile);
        using var viaRecovery = VaultSession.OpenWithRecovery(file, recovery);
        Assert.Single(viaPass.Entries);
        Assert.Throws<WrongCredentialsException>(() => VaultSession.Open(file, NewPass, newKeyfile));
    }
}
