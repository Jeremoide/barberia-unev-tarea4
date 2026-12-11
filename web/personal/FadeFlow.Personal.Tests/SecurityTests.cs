[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
using FadeFlow.Personal;

namespace FadeFlow.Personal.Tests;

public class SecurityTests
{
    // RFC 6238, SHA-1, instante 59; los seis dígitos son el sufijo del vector público.
    [Fact]
    public void TotpMatchesPublicVectorAndRejectsReplay()
    {
        const string publicTestSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        Assert.Equal("287082", StaffTotp.Code(publicTestSecret, 1));
        Assert.Equal(1, StaffTotp.Verify(publicTestSecret, "287082", 59, -1));
        Assert.Equal(-1, StaffTotp.Verify(publicTestSecret, "287082", 59, 1));
        Assert.Equal(-1, StaffTotp.Verify(publicTestSecret, "28708x", 59, -1));
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, true)]
    [InlineData(StaffRoles.Encargado, true)]
    [InlineData(StaffRoles.Recepcionista, true)]
    [InlineData(StaffRoles.Barbero, false)]
    [InlineData("DESCONOCIDO", false)]
    public void AgendaScopeFollowsRole(string role, bool seesAll)
    {
        Assert.Equal(seesAll, StaffRoles.CanSeeAllAppointments(role));
        Assert.Equal(role != "DESCONOCIDO", StaffRoles.IsKnown(role));
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, true)]
    [InlineData(StaffRoles.Encargado, true)]
    [InlineData(StaffRoles.Recepcionista, true)]
    [InlineData(StaffRoles.Barbero, false)]
    public void ClientManagementFollowsRole(string role, bool canManage)
    {
        Assert.Equal(canManage, StaffClients.CanManage(role));
    }

    [Fact]
    public void FormsUseApplicationBaseAndEscapeClientData()
    {
        var html = StaffPages.ClientForm(0,
            new ClientInput("<script>alert(1)</script>", "809 555 1234", ""),
            "public-test-token", basePath: "/personal");
        Assert.Contains("<base href=\"/personal/\">", html);
        Assert.Contains("action=\"clientes/nuevo\"", html);
        Assert.DoesNotContain("<script>alert(1)", html);
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, true)]
    [InlineData(StaffRoles.Encargado, true)]
    [InlineData(StaffRoles.Recepcionista, true)]
    [InlineData(StaffRoles.Barbero, false)]
    public void AppointmentCreationFollowsRole(string role, bool canCreate)
    {
        Assert.Equal(canCreate, StaffScheduling.CanCreate(role));
    }

    [Fact]
    public void BarberAgendaShowsOwnServiceActionsWithoutClientDirectory()
    {
        var barber = new StaffIdentity(2, "Barbero", "barbero", StaffRoles.Barbero, 7);
        var appointment = new StaffAppointment(91, new DateTime(2030, 1, 2, 10, 0, 0),
            "Cliente", "Barbero", "Corte", "PENDIENTE", null, false);
        var page = StaffPages.Agenda(barber, [appointment], "public-test-token", "/personal");
        Assert.Contains("action=\"agenda/91/iniciar\"", page);
        Assert.DoesNotContain("citas/nueva", page);
        Assert.DoesNotContain("clientes/nuevo", page);
    }
}
