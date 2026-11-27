using PetCare;
using PetCare.Routes;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.Urls.Add("http://localhost:5000");
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();

var api = app.MapGroup("/petcare");

api.MapAuthRoutes();
api.MapTutorRoutes();
api.MapPetRoutes();

// Qualquer outra rota retorna 404 em JSON
api.Map("/{**resto}", () => ApiHelper.Erro(404, "Rota não encontrada"));
app.MapFallback(() => ApiHelper.Erro(404, "Rota não encontrada"));

app.Run();