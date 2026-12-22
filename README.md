# StageConnect

**StageConnect** est une plateforme complète de mise en relation entre **étudiants** (recherche de stages PFE / M1) et **recruteurs / entreprises** (gestion des offres, suivi Kanban des candidatures, consultation de CV PDF et messagerie temps réel avec planification d'entretiens visio via SignalR).

> Projet réalisé par **Osama Lababidi**, **Arthur Laumay** et **Adrien Van-Robays**.

---

## Vidéo de démonstration

En cas de difficulté pour lancer le projet localement, vous pouvez consulter la vidéo de démonstration complète ici :

- **Lien YouTube :** `[Insérer le lien de la vidéo YouTube ici]`

---

## Architecture du projet

- **Backend / API & Portail Web Recruteur (`StageConnect.API`)** : ASP.NET Core, SignalR (`/chathub`), Razor Pages (interface recruteur + CSS/JS vanilla).
- **Application Mobile Étudiant (`StageConnect.Mobile`)** : .NET MAUI (XAML, MVVM).

---

## Prérequis

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (ou version supérieure requise par le projet)
- Charge de travail **.NET MAUI** installée (pour l'application mobile) :
  ```bash
  dotnet workload install maui
  ```
- Un émulateur Android / Windows / iOS configuré, ou Visual Studio 2022 avec le workload *.NET Multi-platform App UI development*.

---

## Lancer les applications de A à Z

### 1. Lancer l'API et le Portail Web Recruteur

Ouvrez un terminal dans le dossier du projet API (`StageConnect.API`) :

```bash
cd StageConnect.API
dotnet restore
dotnet run
```

Une fois démarré :
- Le **portail Web Recruteur** est accessible dans votre navigateur à l'adresse affichée dans la console (ex. `https://localhost:xxxx` ou `http://localhost:xxxx`).
- L'**API REST** et le **Hub SignalR** (`/chathub`) sont actifs sur ce même serveur.

---

### 2. Lancer l'application Mobile Étudiant (.NET MAUI)

> Assurez-vous que `StageConnect.API` est **déjà démarré** avant de lancer l'application mobile.

- **Depuis Visual Studio 2022 :**
  1. Ouvrez la solution `.sln`.
  2. Définissez `StageConnect.Mobile` comme projet de démarrage (ou configurez le démarrage multiple avec `StageConnect.API`).
  3. Choisissez la cible (**Windows Machine**, **Émulateur Android**, etc.) et lancez l'exécution (**F5**).

- **Depuis le terminal (exemple Windows) :**
  ```bash
  cd StageConnect.Mobile
  dotnet build -t:Run -f net8.0-windows10.0.19041.0
  ```
  *(Adaptez la cible `-f` selon votre plateforme : `net8.0-android`, `net8.0-ios`, `net8.0-maccatalyst`.)*

---

## Comptes de démonstration

### Portail Web Recruteur
| Rôle | Nom | Email | Mot de passe |
| :--- | :--- | :--- | :--- |
| Recruteur (Sopra Steria) | Valérie Perrin | `valerie.perrin@soprasteria.com` | `Demo1234!` |

> En environnement `Development`, un bouton **« Connexion rapide démo (Valérie Perrin) »** est également disponible sur l'écran de connexion.

### Application Mobile Étudiant
| Rôle | Nom | Email | Mot de passe |
| :--- | :--- | :--- | :--- |
| Étudiant (UGA) | Thomas Dubois | `thomas.dubois@etu.univ-grenoble-alpes.fr` | `Stage2026!` |

> Vous pouvez aussi créer de nouveaux comptes directement depuis l'onglet **Inscription / Créer un compte** sur le portail web et sur l'application mobile.

---

## Dépannage rapide

- **Erreur « Serveur API injoignable »** : vérifiez que `StageConnect.API` est bien lancé et que l'URL configurée dans le mobile correspond au port d'écoute de l'API.
- **Changements CSS/JS non pris en compte sur le site** : effectuez un rechargement forcé dans le navigateur (`Ctrl + F5`).
- **Tiroir CV / modales** : si un panneau ne s'affiche pas correctement après une mise à jour, videz le cache du navigateur.