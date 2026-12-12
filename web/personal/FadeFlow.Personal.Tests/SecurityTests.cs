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

    [Fact]
    public void RolePermissionsPageShowsTheFourLevelsAndRestrictions()
    {
        var html = StaffPages.RolePermissions("/personal");

        Assert.Contains("<base href=\"/personal/\">", html);
        Assert.Contains("Nivel 1", html);
        Assert.Contains("Nivel 2", html);
        Assert.Contains("Nivel 3", html);
        Assert.Contains("Nivel 4", html);
        Assert.Contains("Administrador", html);
        Assert.Contains("Encargado", html);
        Assert.Contains("Recepcionista", html);
        Assert.Contains("Barbero", html);
        Assert.Contains("No puede ver ni modificar cuentas de Administrador", html);
        Assert.Contains("crear o elevar cuentas al rol Encargado", html);
        Assert.Contains("comisiones personales", html);
        Assert.DoesNotContain("módulos que aún no están disponibles", html);
        Assert.Contains("max-width:850px", html);
    }

    [Fact]
    public void RoleHierarchyIsOrderedAndMatchesTheFourOfficialRoles()
    {
        Assert.Equal([1, 2, 3, 4], StaffPermissions.RoleHierarchy.Select(x => x.Level));
        Assert.Equal(
            [StaffRoles.Administrador, StaffRoles.Encargado, StaffRoles.Recepcionista, StaffRoles.Barbero],
            StaffPermissions.RoleHierarchy.Select(x => x.Role));
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, StaffRoles.Administrador, true)]
    [InlineData(StaffRoles.Administrador, StaffRoles.Encargado, true)]
    [InlineData(StaffRoles.Encargado, StaffRoles.Recepcionista, true)]
    [InlineData(StaffRoles.Encargado, StaffRoles.Barbero, true)]
    [InlineData(StaffRoles.Encargado, StaffRoles.Administrador, false)]
    [InlineData(StaffRoles.Encargado, StaffRoles.Encargado, false)]
    [InlineData(StaffRoles.Recepcionista, StaffRoles.Barbero, false)]
    public void UserManagementCannotGrantEqualOrHigherRole(string actorRole, string targetRole, bool expected)
    {
        Assert.Equal(expected, StaffUsers.CanManageRole(actorRole, targetRole));
    }

    [Fact]
    public void UserManagementShowsBarberLinkAndResponsiveActiveToggle()
    {
        var page = StaffPages.Users(
            new UserOptions(
                [new ScheduleOption(4, StaffRoles.Barbero)],
                [new StaffUser(8, "Isaac Pérez", "IsaacPerez", "isaac@example.test",
                    StaffRoles.Barbero, true, true, true)]),
            "csrf-test", "/personal");

        Assert.Contains("Perfil de barbero: Vinculado", page);
        Assert.Contains("class=\"check-option\"", page);
        Assert.Contains("name=\"activo\" checked", page);
        Assert.Contains("2FA lista", page);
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

    [Theory]
    [InlineData(StaffRoles.Administrador, "Citas", true)]
    [InlineData(StaffRoles.Administrador, "Comisiones", true)]
    [InlineData(StaffRoles.Administrador, "Ventas", true)]
    [InlineData(StaffRoles.Administrador, "Caja", true)]
    [InlineData(StaffRoles.Administrador, "Inventario", true)]
    [InlineData(StaffRoles.Encargado, "Citas", true)]
    [InlineData(StaffRoles.Encargado, "Comisiones", false)]
    [InlineData(StaffRoles.Encargado, "Ventas", true)]
    [InlineData(StaffRoles.Encargado, "Caja", true)]
    [InlineData(StaffRoles.Encargado, "Inventario", true)]
    [InlineData(StaffRoles.Recepcionista, "Citas", true)]
    [InlineData(StaffRoles.Recepcionista, "Comisiones", false)]
    [InlineData(StaffRoles.Recepcionista, "Ventas", false)]
    [InlineData(StaffRoles.Recepcionista, "Caja", false)]
    [InlineData(StaffRoles.Recepcionista, "Inventario", false)]
    [InlineData(StaffRoles.Barbero, "Citas", true)]
    [InlineData(StaffRoles.Barbero, "Comisiones", true)]
    [InlineData(StaffRoles.Barbero, "Ventas", false)]
    [InlineData(StaffRoles.Barbero, "Caja", false)]
    [InlineData(StaffRoles.Barbero, "Inventario", false)]
    public void ReportsFollowLeastPrivilegeRoleMatrix(string role, string report, bool allowed)
    {
        Assert.Equal(allowed, StaffReports.Allowed(role, report));
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, true)]
    [InlineData(StaffRoles.Encargado, false)]
    [InlineData(StaffRoles.Recepcionista, false)]
    [InlineData(StaffRoles.Barbero, true)]
    public void OnlyAdministratorsAndBarbersCanRecordService(string role, bool allowed)
    {
        Assert.Equal(allowed, StaffPermissions.CanRecordService(role));
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, true)]
    [InlineData(StaffRoles.Encargado, false)]
    [InlineData(StaffRoles.Recepcionista, false)]
    [InlineData(StaffRoles.Barbero, false)]
    public void OnlyAdministratorCanChangeCriticalSettings(string role, bool allowed)
    {
        Assert.Equal(allowed, StaffPermissions.CanChangeCriticalSettings(role));
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, true, true)]
    [InlineData(StaffRoles.Encargado, true, false)]
    [InlineData(StaffRoles.Recepcionista, false, false)]
    [InlineData(StaffRoles.Barbero, false, false)]
    public void InventoryAndCatalogPermissionsFollowRoleHierarchy(string role, bool inventory, bool catalog)
    {
        Assert.Equal(inventory, StaffPermissions.CanManageInventory(role));
        Assert.Equal(catalog, StaffPermissions.CanManageCatalog(role));
    }

    [Theory]
    [InlineData(StaffRoles.Administrador, true)]
    [InlineData(StaffRoles.Encargado, true)]
    [InlineData(StaffRoles.Recepcionista, false)]
    [InlineData(StaffRoles.Barbero, false)]
    public void ComboCatalogPermissionsAreLimitedToManagementRoles(string role, bool allowed)
    {
        Assert.Equal(allowed, StaffPermissions.CanManageCombos(role));
    }

    [Fact]
    public void ComboCatalogSupportsMultipleProductsAndServicesAndRetainsPastSales()
    {
        var data = new ComboCatalogData(
            [new CatalogItem(1, "Cera", 200m), new CatalogItem(2, "Shampoo", 300m)],
            [new CatalogItem(3, "Corte", 500m), new CatalogItem(4, "Barba", 300m)],
            [new CatalogCombo(8, "Combo corte", 700m, true, new Dictionary<long,int>{{1,2},{2,1}}, new Dictionary<long,int>{{3,1},{4,1}})]);

        var page = StaffPages.ComboCatalog(data, "token", "/personal", 8);

        Assert.Contains("name=\"producto_1\"", page);
        Assert.Contains("name=\"producto_2\"", page);
        Assert.Contains("name=\"servicio_3\"", page);
        Assert.Contains("name=\"servicio_4\"", page);
        Assert.Contains("action=\"combos/catalogo/guardar\"", page);
        Assert.Contains("action=\"combos/catalogo/8/desactivar\"", page);
        Assert.Contains("Las ventas existentes", page);
    }

    [Fact]
    public void InventoryPageShowsStockOperationsToManagerButHidesProductPricingForm()
    {
        var data = new InventoryData([], [], []);
        var manager = new StaffIdentity(2, "Jafet Rodríguez", "JafetRodriguez", StaffRoles.Encargado, 0);
        var page = StaffPages.Inventory(data, manager, "token", "/personal");

        Assert.Contains("action=\"inventario/entradas\"", page);
        Assert.Contains("action=\"inventario/ajustes\"", page);
        Assert.DoesNotContain("action=\"inventario/productos\"", page);
        Assert.Contains("<base href=\"/personal/\">", page);
    }

    [Fact]
    public void CommissionSettingsAreRenderedAsAdministratorControls()
    {
        var page = StaffPages.Settings([new BarberCommissionSetting(10, "Isaac Pérez", "IsaacPerez", 42.5m)], "token", "/personal");

        Assert.Contains("action=\"configuracion/comisiones\"", page);
        Assert.Contains("IsaacPerez", page);
        Assert.Contains("value=\"42.5\"", page);
        Assert.Contains("__RequestVerificationToken", page);
    }

    [Fact]
    public void SettingsExposeAuditedBaseServicePrices()
    {
        var page = StaffPages.Settings([], "token", "/personal", services: [new ServicePriceSetting(9, "Corte clásico", 450m)]);
        Assert.Contains("action=\"configuracion/servicios/9\"", page);
        Assert.Contains("Corte", page);
        Assert.Contains("value=\"450.00\"", page);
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
    public void StaffHomeRendersDashboardAndShortcutsAllowedForRole(
        string role, bool canManageClients, bool canManageUsers, bool canCreateSales)
    {
        var user = new StaffIdentity(1, "Jeremy", "jeremy", role, role == StaffRoles.Barbero ? 7 : 0);
        var data = new StaffDashboardData(
            [new("Citas del período", 4), new("Pendientes", 1), new("Completadas", 3), new("Clientes atendidos", 3)],
            [new("Corte", 3)], [new("11/12", 4)],
            [new(new DateTime(2030, 1, 2, 10, 0, 0), "Cliente", "Corte", "PENDIENTE")],
            new Dictionary<string, decimal>());
        var html = StaffPages.Home(user, data, "csrf-test", new DateOnly(2030, 1, 1), new DateOnly(2030, 1, 7), "/personal");

        Assert.Contains("<base href=\"/personal/\">", html);
        Assert.Contains("class=\"workspace-side\"", html);
        Assert.Contains("class=\"kpis\"", html);
        Assert.Contains("Servicios reservados", html);
        Assert.Contains("Citas por d&#xED;a", html);
        Assert.Contains("href=\"agenda\"", html);
        Assert.Contains("href=\"permisos\"", html);
        Assert.Contains("href=\"reportes\"", html);
        Assert.Equal(canManageClients, html.Contains("href=\"clientes\""));
        Assert.Equal(canManageUsers, html.Contains("href=\"usuarios\""));
        Assert.Equal(canCreateSales, html.Contains("href=\"caja\""));

        user = user with { Name = "<script>Jeremy</script>" };
        html = StaffPages.Home(user, data, "csrf-test", new DateOnly(2030, 1, 1), new DateOnly(2030, 1, 7));
        Assert.DoesNotContain("<script>Jeremy</script>", html);
        Assert.Contains("&lt;script&gt;Jeremy&lt;/script&gt;", html);
    }
}
