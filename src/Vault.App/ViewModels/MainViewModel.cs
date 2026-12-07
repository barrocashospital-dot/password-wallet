using CommunityToolkit.Mvvm.ComponentModel;
using Vault.App.Services;
using Vault.Core;

namespace Vault.App.ViewModels;

public partial class MainViewModel : ObservableObject, IShell
{
    private static readonly TimeSpan RecoveryKeyTimeout = TimeSpan.FromMinutes(10);

    private readonly AppServices _services;
    private readonly IdleLockService _idle;
    private readonly HashSet<string> _unconfirmed = new(StringComparer.OrdinalIgnoreCase);

    public int LockCount { get; private set; }

    [ObservableProperty]
    private ObservableObject? _currentViewModel;

    public MainViewModel(AppServices services, IdleLockService idle, SystemLockService systemLock)
    {
        _services = services;
        _idle = idle;
        idle.Idle += () => LockNow("por inatividade");
        systemLock.Locked += () => LockNow("junto com o Windows");
        ShowStart();
    }

    public void ShowStart() => Navigate(new StartViewModel(this, _services));

    public void ShowCreate() => Navigate(new CreateVaultViewModel(this, _services));

    public void ShowUnlock(string vaultPath, string? notice = null, string? keyfilePath = null) =>
        Navigate(new UnlockViewModel(this, _services, vaultPath, notice, keyfilePath));

    public void ShowRecover() => Navigate(new RecoverViewModel(this, _services));

    public void ShowRecoveryKey(string keyText, string vaultPath, VaultSession? session, Action onConfirmed, string? notice = null) =>
        Navigate(new ShowRecoveryKeyViewModel(keyText, vaultPath, session, () =>
        {
            _unconfirmed.Remove(vaultPath);
            onConfirmed();
        }, _services.Clipboard, notice));

    public void RecoveryKeyNotShown(string vaultPath, string? notice = null)
    {
        _services.Clipboard.ClearNow();
        _unconfirmed.Add(vaultPath);
        var warning = "O cofre foi bloqueado antes de você confirmar a chave de recuperação. Desbloqueie e gere uma nova em Segurança.";
        ShowUnlock(vaultPath, string.IsNullOrEmpty(notice) ? warning : $"{notice} {warning}");
    }

    public void ShowVault(VaultSession session, string vaultPath)
    {
        var vault = new VaultViewModel(this, _services, session, vaultPath);
        Navigate(vault);
        if (_unconfirmed.Contains(vaultPath)) vault.OfferNewRecoveryKey();
    }

    public bool OnClosing()
    {
        if (CurrentViewModel is not VaultViewModel vault) return true;

        vault.SaveIfDirty();
        if (!vault.IsDirty) return true;

        return _services.Dialogs.Confirm(
            $"Não foi possível salvar as alterações ({vault.SaveError}). Fechar mesmo assim e perder as alterações?");
    }

    private void LockNow(string reason)
    {
        LockCount++;

        switch (CurrentViewModel)
        {
            case VaultViewModel vault:
                vault.ForceLock(reason);
                break;

            case ShowRecoveryKeyViewModel screen:
                RecoveryKeyNotShown(screen.VaultPath, screen.Notice);
                break;

            case UnlockViewModel unlock:
                unlock.ClearSecrets();
                break;

            case CreateVaultViewModel:
            case RecoverViewModel:
                ShowStart();
                break;
        }
    }

    private void Navigate(ObservableObject next)
    {
        var previous = CurrentViewModel;
        CurrentViewModel = next;
        _idle.UseTimeout(next is ShowRecoveryKeyViewModel ? RecoveryKeyTimeout : null);
        (previous as IDisposable)?.Dispose();
    }
}
