using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vault.App.Services;
using Vault.Core;
using Vault.Core.Storage;

namespace Vault.App.ViewModels;

public partial class StartViewModel : ObservableObject
{
    private readonly IShell _shell;
    private readonly AppServices _services;

    [ObservableProperty]
    private string _error = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BringVaultCommand))]
    private bool _isBusy;

    public StartViewModel(IShell shell, AppServices services)
    {
        _shell = shell;
        _services = services;
    }

    [RelayCommand]
    private void CreateVault() => _shell.ShowCreate();

    [RelayCommand]
    private void RecoverVault() => _shell.ShowRecover();

    [RelayCommand]
    private void OpenVault()
    {
        var path = _services.Files.PickVaultToOpen();
        if (path is not null)
            _shell.ShowUnlock(path);
    }

    [RelayCommand(CanExecute = nameof(CanBring))]
    private async Task BringVaultAsync()
    {
        Error = "";
        var source = _services.Files.PickVaultToOpen();
        if (source is null) return;

        IsBusy = true;
        try
        {
            var name = Path.GetFileNameWithoutExtension(source);
            var sameName = Path.Combine(AppPaths.DefaultFolder, $"{name}.vault");
            var neighbour = Path.Combine(Path.GetDirectoryName(source) ?? "", Keyfile.FileName);
            var keyfile = File.Exists(neighbour) ? neighbour : null;

            if (File.Exists(sameName) && VaultStorage.Load(sameName).AsSpan().SequenceEqual(VaultStorage.Load(source)))
            {
                _shell.ShowUnlock(sameName, "Esse cofre já está neste computador.", keyfile);
                return;
            }

            var destination = AppPaths.NextFreeVaultPath(name);
            var question = $"Copiar este cofre para o computador?\n\nDe: {source}\nPara: {destination}\n\nO original continua onde está.";
            if (File.Exists(sameName))
                question += "\n\nJá existe aqui outro cofre com esse nome. Ele não será apagado: o novo ganha um número.";
            if (!_services.Dialogs.Confirm(question)) return;

            await Task.Run(() =>
            {
                Directory.CreateDirectory(AppPaths.DefaultFolder);
                VaultStorage.CopyVerified(source, destination);
            });

            _shell.ShowUnlock(destination,
                $"Cofre copiado para este computador: {destination}. Agora são duas cópias, e o que mudar numa não aparece na outra. " +
                $"Depois de conferir que abre, você pode apagar do pendrive SÓ o arquivo {Path.GetFileName(source)}: ele continua abrindo com as credenciais de hoje. " +
                $"NÃO apague o {Keyfile.FileName} nem formate o pendrive: é o arquivo-chave que abre o cofre.",
                keyfile);
        }
        catch (CorruptVaultException)
        {
            Error = "Esse arquivo não é um cofre válido ou está corrompido.";
        }
        catch (UnsupportedVersionException ex)
        {
            Error = ex.Message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = $"Não foi possível copiar: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanBring() => !IsBusy;
}
