using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Auth;
using StageConnect.API.Data;
using StageConnect.Shared.Dtos;
using UglyToad.PdfPig;

namespace StageConnect.API.Controllers;

[Authorize]
[ApiController]
[Route("api/profil")]
public class ProfilController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<ProfilController> _logger;
    private readonly string _cvFolder;

    private static readonly (string Badge, string[] Aliases)[] DictionnaireCompetences =
    [
        // Langages
        ("C#", ["c#", "csharp", "c sharp"]),
        ("C++", ["c++", "cpp"]),
        ("Java", ["java"]),
        ("Python", ["python"]),
        ("JavaScript", ["javascript", "ecmascript", "js"]),
        ("TypeScript", ["typescript", "ts"]),
        ("PHP", ["php"]),
        ("Kotlin", ["kotlin"]),
        ("Swift", ["swift"]),
        ("Dart", ["dart"]),
        ("Rust", ["rust"]),
        ("Ruby", ["ruby"]),
        ("Scala", ["scala"]),
        ("SQL", ["sql"]),
        ("PL/SQL", ["pl/sql", "plsql"]),
        ("T-SQL", ["t-sql", "tsql"]),
        ("Bash", ["bash", "shell script"]),
        ("PowerShell", ["powershell"]),
        ("MATLAB", ["matlab"]),
        ("VHDL", ["vhdl"]),
        ("Assembly", ["assembleur", "assembly"]),

        // Web & Mobile
        (".NET MAUI", [".net maui", "maui"]),
        ("ASP.NET Core", ["asp.net core", "asp.net"]),
        (".NET", [".net", "dotnet"]),
        ("Entity Framework", ["entity framework", "ef core"]),
        ("Blazor", ["blazor"]),
        ("WPF", ["wpf"]),
        ("HTML", ["html", "html5"]),
        ("CSS", ["css", "css3"]),
        ("Sass", ["sass", "scss"]),
        ("Tailwind CSS", ["tailwind", "tailwindcss"]),
        ("Bootstrap", ["bootstrap"]),
        ("Angular", ["angular"]),
        ("React Native", ["react native"]),
        ("React", ["react", "reactjs", "react.js"]),
        ("Vue.js", ["vue.js", "vuejs", "vue"]),
        ("Next.js", ["next.js", "nextjs"]),
        ("Node.js", ["node.js", "nodejs"]),
        ("Express.js", ["express.js", "expressjs"]),
        ("Django", ["django"]),
        ("Flask", ["flask"]),
        ("FastAPI", ["fastapi"]),
        ("Spring Boot", ["spring boot"]),
        ("Symfony", ["symfony"]),
        ("Laravel", ["laravel"]),
        ("Flutter", ["flutter"]),
        ("Android", ["android"]),
        ("iOS", ["ios"]),
        ("Unity", ["unity"]),
        ("GraphQL", ["graphql"]),
        ("REST API", ["rest api", "api rest", "restful"]),
        ("SignalR", ["signalr"]),
        ("WebSocket", ["websocket", "websockets"]),
        ("gRPC", ["grpc"]),

        // Bases de données
        ("PostgreSQL", ["postgresql", "postgres"]),
        ("MySQL", ["mysql"]),
        ("SQLite", ["sqlite"]),
        ("SQL Server", ["sql server", "mssql"]),
        ("Oracle", ["oracle db", "oracle"]),
        ("MongoDB", ["mongodb", "mongo"]),
        ("Redis", ["redis"]),
        ("Firebase", ["firebase"]),
        ("Supabase", ["supabase"]),
        ("Elasticsearch", ["elasticsearch"]),

        // DevOps / Cloud / Outils
        ("Docker", ["docker"]),
        ("Kubernetes", ["kubernetes", "k8s"]),
        ("Git", ["git"]),
        ("GitHub", ["github"]),
        ("GitLab", ["gitlab"]),
        ("CI/CD", ["ci/cd", "cicd"]),
        ("Jenkins", ["jenkins"]),
        ("Azure", ["azure"]),
        ("AWS", ["aws", "amazon web services"]),
        ("GCP", ["gcp", "google cloud"]),
        ("Linux", ["linux", "ubuntu", "debian"]),
        ("Terraform", ["terraform"]),
        ("Ansible", ["ansible"]),
        ("Nginx", ["nginx"]),
        ("Postman", ["postman"]),
        ("Swagger", ["swagger", "openapi"]),
        ("Jira", ["jira"]),
        ("Figma", ["figma"]),

        // Data / IA
        ("Machine Learning", ["machine learning"]),
        ("Deep Learning", ["deep learning"]),
        ("TensorFlow", ["tensorflow"]),
        ("PyTorch", ["pytorch"]),
        ("Scikit-learn", ["scikit-learn", "sklearn"]),
        ("Pandas", ["pandas"]),
        ("NumPy", ["numpy"]),
        ("OpenCV", ["opencv"]),
        ("NLP", ["nlp", "traitement automatique du langage"]),
        ("Power BI", ["power bi", "powerbi"]),
        ("Tableau", ["tableau"]),
        ("Hadoop", ["hadoop"]),
        ("Spark", ["apache spark", "pyspark"]),

        // Architecture / Méthodes / Sécurité / Tests
        ("MVVM", ["mvvm"]),
        ("MVC", ["mvc"]),
        ("Microservices", ["microservices", "microservice"]),
        ("UML", ["uml"]),
        ("Agile", ["agile"]),
        ("Scrum", ["scrum"]),
        ("Kanban", ["kanban"]),
        ("DevOps", ["devops"]),
        ("TDD", ["tdd"]),
        ("xUnit", ["xunit"]),
        ("JUnit", ["junit"]),
        ("Selenium", ["selenium"]),
        ("Cypress", ["cypress"]),
        ("OAuth", ["oauth", "oauth2"]),
        ("JWT", ["jwt"]),
        ("OWASP", ["owasp"]),
        ("Cybersécurité", ["cybersécurité", "cybersecurite", "cybersecurity"])
    ];

    private static readonly (string Badge, string Pattern)[] CompetencesSensiblesCasse =
    [
        ("C", @"(?:\blangage\s+C\b|\bC\s*/\s*C\+\+|\bC\s*&\s*C\+\+|(?:^|(?<=[,;/|•·\-:(\s]))C(?=\s*[,;/|•·\-):]|$))"),
        ("R", @"(?:\blangage\s+R\b|(?:^|(?<=[,;/|•·\-:(\s]))R(?=\s*[,;/|•·\-):]|$))"),
        ("Go", @"(?:\bGolang\b|\blangage\s+Go\b|(?:^|(?<=[,;/|•·\-:(\s]))Go(?=\s*[,;/|•·\-):]|$))")
    ];

    public ProfilController(AppDbContext db, IWebHostEnvironment env, ILogger<ProfilController> logger)
    {
        _db = db;
        _logger = logger;
        _cvFolder = Path.Combine(env.ContentRootPath, "Uploads", "cv");
    }

    [AllowAnonymous]
    [HttpGet("/api/referentiel/competences")]
    public ActionResult<IEnumerable<string>> GetReferentielCompetences()
    {
        var competences = DictionnaireCompetences.Select(x => x.Badge)
            .Concat(CompetencesSensiblesCasse.Select(x => x.Badge))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Ok(competences);
    }

    [Authorize(Roles = "Etudiant")]
    [HttpPost("{id:int}/cv/upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10_485_760)]
    public async Task<ActionResult<LoginResponseDto>> UploadCv(
        int id,
        IFormFile? file,
        [FromQuery] bool remplacerBadges = false)
    {
        if (id <= 0 || id != User.GetEtudiantId())
            return Forbid();

        var candidat = await _db.Candidats.FindAsync(id);
        if (candidat == null)
            return NotFound(new { message = "Candidat introuvable." });

        if (file == null || file.Length == 0)
            return BadRequest(new { message = "Aucun fichier PDF sélectionné." });

        if (file.Length > 10_485_760)
            return BadRequest(new { message = "La taille maximale du CV est de 10 Mo." });

        if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Seuls les fichiers au format PDF sont acceptés." });

        Directory.CreateDirectory(_cvFolder);
        var destination = Path.Combine(_cvFolder, $"candidat_{id}.pdf");

        await using (var source = file.OpenReadStream())
        {
            byte[] header = new byte[4];
            var total = 0;
            while (total < 4)
            {
                var n = await source.ReadAsync(header.AsMemory(total, 4 - total));
                if (n == 0) break;
                total += n;
            }

            if (total < 4 || header[0] != 0x25 || header[1] != 0x50 || header[2] != 0x44 || header[3] != 0x46)
                return BadRequest(new { message = "Le fichier fourni n'est pas un PDF valide." });

            await using var target = System.IO.File.Create(destination);
            await target.WriteAsync(header.AsMemory(0, total));
            await source.CopyToAsync(target);
        }

        _logger.LogInformation("CV enregistré sur disque : {Path}", destination);

        var texteCv = ExtraireTextePdf(destination);
        var detectees = ExtraireCompetences(texteCv);

        var existantes = (candidat.BadgesTechniquesCsv ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        List<string> badgesFinaux = (remplacerBadges && detectees.Count > 0)
            ? detectees
            : existantes.Concat(detectees).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        candidat.CvPdfFileName = Path.GetFileName(file.FileName);
        candidat.BadgesTechniquesCsv = string.Join(", ", badgesFinaux);
        candidat.TauxCompletion = badgesFinaux.Count > 0 ? 100 : 85;
        await _db.SaveChangesAsync();

        Response.Headers["X-Cv-Skills-Detected"] = detectees.Count.ToString();

        return Ok(new LoginResponseDto
        {
            EtudiantId = candidat.Id,
            NomComplet = candidat.NomComplet,
            Email = candidat.EmailUniversitaire,
            Role = "Etudiant",
            Diplome = candidat.Diplome,
            Etablissement = candidat.Etablissement,
            Formation = $"{candidat.Diplome} — {candidat.Etablissement}",
            CvPdfFileName = candidat.CvPdfFileName,
            TauxCompletion = candidat.TauxCompletion,
            BadgesTechniques = badgesFinaux
        });
    }

    [HttpGet("{id:int}/cv/file")]
    [HttpHead("{id:int}/cv/file")]
    public async Task<IActionResult> GetCvFile(int id, [FromQuery] bool download = false)
    {
        if (id <= 0) return BadRequest();

        if (User.IsEtudiant())
        {
            if (id != User.GetEtudiantId()) return Forbid();
        }
        else if (User.IsRecruteur())
        {
            var myEmail = User.GetEmail();
            var aPostuleChezMoi = await (
                from c in _db.Candidatures
                join o in _db.OffresStages on c.OffreStageId equals o.Id
                where c.CandidatId == id && o.RecruteurEmail.ToLower() == myEmail
                select c.Id
            ).AnyAsync();

            if (!aPostuleChezMoi) return Forbid();
        }
        else
        {
            return Forbid();
        }

        var candidat = await _db.Candidats.FindAsync(id);
        if (candidat == null) return NotFound();

        var fullPath = Path.Combine(_cvFolder, $"candidat_{id}.pdf");
        if (!System.IO.File.Exists(fullPath))
        {
            _logger.LogWarning("Fichier CV introuvable : {Path}", fullPath);
            return NotFound(new { message = "Aucun fichier PDF déposé pour ce candidat." });
        }

        var safeName = Regex.Replace(Path.GetFileName(candidat.CvPdfFileName), @"[^a-zA-Z0-9._-]", "_");
        if (string.IsNullOrWhiteSpace(safeName) || !safeName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            safeName = $"cv_candidat_{id}.pdf";

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.ContentDisposition = download
            ? $"attachment; filename=\"{safeName}\""
            : $"inline; filename=\"{safeName}\"";

        return PhysicalFile(fullPath, "application/pdf", enableRangeProcessing: true);
    }

    private static string ExtraireTextePdf(string fullPath)
    {
        try
        {
            var sb = new StringBuilder();
            using var document = PdfDocument.Open(fullPath);
            foreach (var page in document.GetPages())
            {
                var mots = string.Join(" ", page.GetWords().Select(w => w.Text));
                sb.AppendLine(string.IsNullOrWhiteSpace(mots) ? page.Text : mots);
            }

            return Regex.Replace(sb.ToString().Replace('\u00A0', ' '), @"\s+", " ").Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    private static List<string> ExtraireCompetences(string texte)
    {
        if (string.IsNullOrWhiteSpace(texte))
            return new List<string>();

        var result = new List<string>();

        foreach (var (badge, aliases) in DictionnaireCompetences)
        {
            var trouve = aliases.Any(alias =>
            {
                var pattern = $@"(?<![a-zA-Z0-9+#]){Regex.Escape(alias)}(?![a-zA-Z0-9+#])";
                return Regex.IsMatch(texte, pattern, RegexOptions.IgnoreCase);
            });

            if (trouve && !result.Contains(badge, StringComparer.OrdinalIgnoreCase))
                result.Add(badge);
        }

        foreach (var (badge, pattern) in CompetencesSensiblesCasse)
        {
            if (Regex.IsMatch(texte, pattern) && !result.Contains(badge, StringComparer.OrdinalIgnoreCase))
                result.Add(badge);
        }

        return result;
    }
}