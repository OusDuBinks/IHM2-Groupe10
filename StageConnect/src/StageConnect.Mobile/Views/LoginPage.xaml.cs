using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Views;

public partial class LoginPage : ContentPage
{
    private readonly ApiService _api;
    private bool _modeInscription;

    public LoginPage()
    {
        InitializeComponent();
        _api = IPlatformApplication.Current?.Services.GetService<ApiService>() ?? new ApiService();
    }

    private void OnToggleModeClicked(object sender, EventArgs e)
    {
        _modeInscription = !_modeInscription;
        ErrorLabel.IsVisible = false;

        RegisterFieldsLayout.IsVisible = _modeInscription;
        PasswordRulesBorder.IsVisible = _modeInscription;
        FormTitleLabel.Text = _modeInscription ? "Créer un compte étudiant" : "Connexion étudiant";
        SubmitButton.Text = _modeInscription ? "Créer mon compte →" : "Se connecter →";
        ToggleModeButton.Text = _modeInscription
            ? "Déjà inscrit ? Se connecter"
            : "Pas encore de compte ? Créer un compte";

        if (_modeInscription)
        {
            EmailEntry.Text = string.Empty;
            PasswordEntry.Text = string.Empty;
            MettreAJourReglesMotDePasse(string.Empty);
        }
        else
        {
            EmailEntry.Text = "thomas.dubois@etu.univ-grenoble-alpes.fr";
        }
    }

    private void OnPasswordTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_modeInscription)
            MettreAJourReglesMotDePasse(e.NewTextValue);
    }

    private void MettreAJourReglesMotDePasse(string? password)
    {
        var pwd = password ?? string.Empty;
        MajRegle(RuleLenLabel, pwd.Length >= 8, "8 caractères minimum");
        MajRegle(RuleUpperLabel, Regex.IsMatch(pwd, "[A-Z]"), "1 majuscule (A-Z)");
        MajRegle(RuleLowerLabel, Regex.IsMatch(pwd, "[a-z]"), "1 minuscule (a-z)");
        MajRegle(RuleNumLabel, Regex.IsMatch(pwd, "[0-9]"), "1 chiffre (0-9)");
        MajRegle(RuleSpecLabel, Regex.IsMatch(pwd, @"[^a-zA-Z0-9]"), "1 caractère spécial (!, @, #, ?...)");
    }

    private static void MajRegle(Label label, bool valide, string texte)
    {
        label.Text = $"{(valide ? "✓" : "○")} {texte}";
        label.TextColor = Color.FromArgb(valide ? "#059669" : "#64748B");
    }

    private static bool EstMotDePasseValide(string pwd) =>
        pwd.Length >= 8
        && Regex.IsMatch(pwd, "[A-Z]")
        && Regex.IsMatch(pwd, "[a-z]")
        && Regex.IsMatch(pwd, "[0-9]")
        && Regex.IsMatch(pwd, @"[^a-zA-Z0-9]");

    private async void OnSubmitClicked(object sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;
        SubmitButton.IsEnabled = false;

        try
        {
            var email = EmailEntry.Text?.Trim() ?? string.Empty;
            var password = PasswordEntry.Text ?? string.Empty;

            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            {
                AfficherErreur("Veuillez saisir une adresse e-mail universitaire valide.");
                return;
            }

            if (_modeInscription && !EstMotDePasseValide(password))
            {
                AfficherErreur("Le mot de passe ne respecte pas tous les critères de sécurité.");
                return;
            }

            if (!_modeInscription && string.IsNullOrWhiteSpace(password))
            {
                AfficherErreur("Veuillez saisir votre mot de passe.");
                return;
            }

            LoginResponseDto? profil;

            if (_modeInscription)
            {
                var nom = FullNameEntry.Text?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(nom))
                {
                    AfficherErreur("Veuillez saisir votre nom complet.");
                    return;
                }

                var diplome = DiplomeEntry.Text?.Trim();
                var etablissement = EtablissementEntry.Text?.Trim();

                profil = await _api.InscriptionAsync(new RegisterRequestDto
                {
                    NomComplet = nom,
                    Email = email,
                    Password = password,
                    Diplome = string.IsNullOrWhiteSpace(diplome) ? "Master Informatique" : diplome,
                    Etablissement = string.IsNullOrWhiteSpace(etablissement) ? "UGA" : etablissement
                });
            }
            else
            {
                profil = await _api.ConnexionAsync(email, password);
                if (profil == null)
                {
                    AfficherErreur("E-mail ou mot de passe incorrect (mot de passe démo : Stage2026!).");
                    return;
                }
            }

            if (profil != null)
            {
                var shell = IPlatformApplication.Current?.Services.GetService<AppShell>() ?? new AppShell();
                if (Application.Current?.Windows.Count > 0)
                    Application.Current.Windows[0].Page = shell;
            }
        }
        catch (Exception ex)
        {
            AfficherErreur(ex.Message);
        }
        finally
        {
            SubmitButton.IsEnabled = true;
        }
    }

    private void AfficherErreur(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}