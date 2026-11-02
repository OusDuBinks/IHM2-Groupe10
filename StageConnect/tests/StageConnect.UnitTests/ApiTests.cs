using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Controllers;
using StageConnect.API.Data;
using StageConnect.Shared.Dtos;
using Xunit;

namespace StageConnect.UnitTests;
public class ApiTests
{
    [Fact]
    public async Task CreateAndFilterStages_ShouldReturnMatchingOffers()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase("StageConnectTestDb").Options;
        await using var db = new AppDbContext(options);
        var controller = new StagesController(db);
        await controller.CreateOffre(new OffreStageDto { Titre = "Stage DÃ©veloppeur .NET MAUI", Entreprise = "Sopra Steria", Localisation = "Grenoble", DureeMois = 6, Gratification = 1250, TeletravailAutorise = true });
        var result = await controller.GetOffres(recherche: "MAUI", dureeMin: 6, teletravail: true);
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Single(Assert.IsAssignableFrom<IEnumerable<OffreStageDto>>(ok.Value));
    }
}
