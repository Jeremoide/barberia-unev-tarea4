[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
using FadeFlow.Personal;
using MySqlConnector;

namespace FadeFlow.Personal.Tests;

public class SecurityTests
{
    [Fact]
    public void MySqlConnectionStringDropsOnlyJavaSpecificOptions()
    {
        const string input = "Server=mysql.example;Database=fadeflow;User ID=portal;Password=synthetic-test;SslMode=VerifyCA;SslCa=C:\\fadeflow-private\\ca.pem;Connect Timeout=5;Socket Timeout=5000;connectionTimeZone=America/Santo_Domingo";

        var parsed = new MySqlConnectionStringBuilder(
            StaffConnectionString.NormalizeForMySqlConnector(input));

        Assert.Equal("mysql.example", parsed.Server);
        Assert.Equal("fadeflow", parsed.Database);
        Assert.Equal("portal", parsed.UserID);
        Assert.Equal("synthetic-test", parsed.Password);
        Assert.Equal(MySqlSslMode.VerifyCA, parsed.SslMode);
        Assert.Equal(@"C:\fadeflow-private\ca.pem", parsed.SslCa);
        Assert.Equal(5u, parsed.ConnectionTimeout);
        Assert.DoesNotContain("socketTimeout", parsed.ConnectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connectionTimeZone", parsed.ConnectionString, StringComparison.OrdinalIgnoreCase);
    }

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

    [Theory]
    [InlineData(StaffRoles.Administrador, true, true, true)]
    [InlineData(StaffRoles.Encargado, true, true, true)]
    [InlineData(StaffRoles.Recepcionista, true, false, true)]
    [InlineData(StaffRoles.Barbero, false, false, false)]
    public void StaffHomeRendersStyledShortcutsAllowedForRole(
        string role, bool canManageClients, bool canManageUsers, bool canCreateSales)
    {
        var html = StaffPages.Home("Jeremy", role, "csrf-test", "/personal");

        Assert.Contains("<base href=\"/personal/\">", html);
        Assert.Contains("class=\"panel dashboard-panel\"", html);
        Assert.Contains("class=\"grid quick-links\"", html);
        Assert.Contains("class=\"quick-link\" href=\"agenda\"", html);
        Assert.Contains("class=\"quick-link\" href=\"reportes\"", html);
        Assert.Equal(canManageClients, html.Contains("class=\"quick-link\" href=\"clientes\""));
        Assert.Equal(canManageUsers, html.Contains("class=\"quick-link\" href=\"usuarios\""));
        Assert.Equal(canCreateSales, html.Contains("class=\"quick-link\" href=\"caja\""));
        Assert.DoesNotContain("<script>Jeremy</script>", StaffPages.Home(
            "<script>Jeremy</script>", role, "csrf-test"));
    }
}
