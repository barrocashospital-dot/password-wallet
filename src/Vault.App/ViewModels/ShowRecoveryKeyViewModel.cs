using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vault.App.Services;
using Vault.Core;
using Vault.Core.Crypto;

namespace Vault.App.ViewModels;

public partial class ShowRecoveryKeyViewModel : ObservableObject, IDisposable
{
    private readonly Action _onConfirmed;
    private readonly VaultSession? _session;
    private bool _confirmed;

    public string VaultPath { get; }
    private readonly IClipboardService _clipboard;

    public string KeyText { get; }

    public IReadOnlyList<string> NumberedWords { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
    [NotifyPropertyChangedFor(nameof(TypedBackHint))]
    private string _typedBack = "";

    public string TypedBackHint
    {
        get
        {
            var problem = RecoveryKey.Problem(TypedBack);
            if (problem.Length > 0) return problem;
            if (TypedBack.Trim().Length > 0 && !CanContinue())
                return "Essas palavras são válidas, mas não são as desta chave. Confira.";
            return "";
        }
    }

    [ObservableProperty]
    private string _copyLabel = "Copiar";

    public string Notice { get; }

    public bool HasNotice => Notice.Length > 0;

    public ShowRecoveryKeyViewModel(string keyText, string vaultPath, VaultSession? session, Action onConfirmed,
        IClipboardService clipboard, string? notice = null)
    {
        VaultPath = vaultPath;
        _session = session;
        Notice = notice ?? "";
        _clipboard = clipboard;
        KeyText = keyText;
        NumberedWords = keyText.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select((w, i) => $"{i + 1}. {w}")
            .ToList();
        _onConfirmed = onConfirmed;
    }

    [RelayCommand]
    private void Copy()
    {
        _clipboard.CopySensitive(KeyText);
        CopyLabel = "Copiada (some em 15 s)";
    }

    [RelayCommand(CanExecute = nameof(CanContinue))]
    private void Continue()
    {
        _confirmed = true;
        _onConfirmed();
    }

    public void Dispose()
    {
        if (!_confirmed) _session?.Dispose();
    }

    private bool CanContinue() =>
        RecoveryKey.TryParse(TypedBack, out var typed) &&
        RecoveryKey.TryParse(KeyText, out var real) &&
        typed.AsSpan().SequenceEqual(real);
}
