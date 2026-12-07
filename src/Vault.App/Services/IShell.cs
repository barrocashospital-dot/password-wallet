using Vault.Core;

namespace Vault.App.Services;

public interface IShell
{
    int LockCount { get; }
    void ShowStart();
    void ShowCreate();
    void ShowUnlock(string vaultPath, string? notice = null, string? keyfilePath = null);
    void ShowRecover();
    void ShowRecoveryKey(string keyText, string vaultPath, VaultSession? session, Action onConfirmed, string? notice = null);
    void RecoveryKeyNotShown(string vaultPath, string? notice = null);
    void ShowVault(VaultSession session, string vaultPath);
}
