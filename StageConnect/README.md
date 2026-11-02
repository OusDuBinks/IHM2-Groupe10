# StageConnect - Reseau Professionnel Etudiants & Recruteurs (.NET MAUI & ASP.NET Core)

## Lancement rapide (.NET 10)
1. **Lancer l'API et le Portail Recruteur** :
   `dotnet run --project src/StageConnect.API/StageConnect.API.csproj --urls "http://localhost:5000"`
2. **Lancer l'application Mobile (.NET MAUI)** :
   - Windows 11 : `dotnet build src/StageConnect.Mobile/StageConnect.Mobile.csproj -t:Run -f net10.0-windows10.0.19041.0`
   - macOS : `dotnet build src/StageConnect.Mobile/StageConnect.Mobile.csproj -t:Run -f net10.0-maccatalyst`
