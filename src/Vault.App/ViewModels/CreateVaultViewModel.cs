using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vault.App.Services;
using Vault.Core;
using Vault.Core.Storage;

namespace Vault.App.ViewModels;

public partial class CreateVaultViewModel : ObservableObject
{
    private readonly IShell _shell;
    private readonly AppServices _services;

    public ObservableCollection<DriveOption> Drives { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PassphraseHint))]
    private string _passphrase = "";

    [ObservableProperty]
    private string _confirmation = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DriveWarning))]
    private DriveOption? _selectedDrive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeyfileHint))]
    private string _keyfilePath = "";

    [ObservableProperty]
    private string _vaultPath = "";

    [ObservableProperty]
    private string _error = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private bool _isBusy;

    public string PassphraseHint =>
        $"{Passphrase.Length} / {PassphrasePolicy.MinLength}";

    public string DriveWarning => SelectedDrive?.Warning ?? "";

    public string KeyfileHint =>
        File.Exists(KeyfilePath)
            ? "Já existe um arquivo-chave aqui: ele será usado também para este cofre."
            : "";

    public CreateVaultViewModel(IShell shell, AppServices services)
    {
        _shell = shell;
        _services = services;
        VaultPath = AppPaths.NextFreeVaultPath();
        RefreshDrives();
    }

    partial void OnSelectedDriveChanged(DriveOption? value)
    {
        if (value is not null)
            KeyfilePath = AppPaths.KeyfilePathFor(value);
    }

    [RelayCommand]
    private void RefreshDrives()
    {
        Drives.Clear();
        foreach (var drive in _services.Keyfiles.AvailableDrives())
            Drives.Add(drive);
        SelectedDrive = Drives.FirstOrDefault();
    }

    [RelayCommand]
    private void BrowseKeyfile()
    {
        var path = _services.Files.PickKeyfileToCreate();
        if (path is not null) KeyfilePath = path;
    }

    [RelayCommand]
    private void BrowseVault()
    {
        var path = _services.Files.PickVaultToCreate();
        if (path is not null) VaultPath = path;
    }

    [RelayCommand]
    private void Back() => _shell.ShowStart();

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        Error = "";
        if (!PassphrasePolicy.IsAcceptable(Passphrase))
        {
            Error = $"A frase precisa ter pelo menos {PassphrasePolicy.MinLength} caracteres.";
            return;
        }
        if (Passphrase != Confirmation)
        {
            Error = "As frases não conferem.";
            return;
        }
        if (string.IsNullOrWhiteSpace(KeyfilePath))
        {
            Error = "Escolha onde gravar o arquivo-chave (de preferência, no pendrive).";
            return;
        }
        if (string.IsNullOrWhiteSpace(VaultPath))
        {
            Error = "Escolha onde gravar o arquivo do cofre.";
            return;
        }
        if (File.Exists(VaultPath))
        {
            Error = "Já existe um cofre neste local. Escolha outro nome para não apagá-lo.";
            return;
        }

        IsBusy = true;
        try
        {
            var pass = Passphrase;
            var keyfilePath = KeyfilePath;
            var vaultPath = VaultPath;
            var locksBefore = _shell.LockCount;

            var (session, recovery) = await Task.Run(() =>
            {
                var folder = Path.GetDirectoryName(keyfilePath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                var vaultFolder = Path.GetDirectoryName(vaultPath);
                if (!string.IsNullOrEmpty(vaultFolder)) Directory.CreateDirectory(vaultFolder);
                var reusing = File.Exists(keyfilePath);
                var keyfile = reusing ? Keyfile.Read(keyfilePath) : Keyfile.Create(keyfilePath);
                try
                {
                    var created = VaultSession.Create(pass, keyfile);
                    VaultStorage.SaveAtomic(vaultPath, created.Session.Save());
                    return created;
                }
                catch
                {
                    if (!reusing) File.Delete(keyfilePath);
                    throw;
                }
            });

            Passphrase = "";
            Confirmation = "";
            if (_shell.LockCount != locksBefore)
            {
                session.Dispose();
                _shell.RecoveryKeyNotShown(vaultPath);
                return;
            }
            _shell.ShowRecoveryKey(recovery, vaultPath, session, () => _shell.ShowVault(session, vaultPath));
        }
        catch (WrongCredentialsException)
        {
            Error = "O arquivo-chave existente é inválido. Escolha outro local.";
        }
        catch (IOException ex)
        {
            Error = $"Não foi possível gravar os arquivos: {ex.Message}";
        }
        catch (UnauthorizedAccessException ex)
        {
            Error = $"Sem permissão para gravar: {ex.Message} Escolha outra pasta em \"Outro local\".";
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            Error = $"Caminho inválido: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanCreate() => !IsBusy;
}
