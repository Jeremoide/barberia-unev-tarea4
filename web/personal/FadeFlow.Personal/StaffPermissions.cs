namespace FadeFlow.Personal;

/// <summary>
/// Central policy for the staff portal. UI navigation and server-side services
/// must use the same policy so hidden links are never the only access control.
/// </summary>
public static class StaffPermissions
{
    public static bool CanViewReport(string role, string kind) => kind switch
    {
        "Citas" => StaffRoles.IsKnown(role),
        "Comisiones" => role is StaffRoles.Administrador or StaffRoles.Barbero,
        "Ventas" or "Caja" => role is StaffRoles.Administrador or StaffRoles.Encargado,
        "Inventario" => role is StaffRoles.Administrador or StaffRoles.Encargado,
        _ => false
    };

    public static bool CanManageInventory(string role) =>
        role is StaffRoles.Administrador or StaffRoles.Encargado;

    public static bool CanManageCatalog(string role) =>
        role == StaffRoles.Administrador;

    public static bool CanManageCombos(string role) =>
        role is StaffRoles.Administrador or StaffRoles.Encargado;

    public static bool CanChangeCriticalSettings(string role) =>
        role == StaffRoles.Administrador;

    public static bool CanRecordService(string role) =>
        role is StaffRoles.Administrador or StaffRoles.Barbero;

    public static string DisplayRole(string role) => role switch
    {
        StaffRoles.Administrador => "Administrador",
        StaffRoles.Encargado => "Encargado",
        StaffRoles.Recepcionista => "Recepcionista",
        StaffRoles.Barbero => "Barbero",
        _ => "Sin rol válido"
    };

    public static (string Summary, string Restriction) HomeScope(string role) => role switch
    {
        StaffRoles.Administrador => (
            "Acceso a agenda, clientes, usuarios, caja, ventas, combos, inventario, comisiones y configuración financiera.",
            "Los módulos que aún no están disponibles en el portal se completarán en los siguientes pasos."),
        StaffRoles.Encargado => (
            "Operación diaria: agenda, clientes, supervisión de usuarios, caja, ventas, combos, inventario y reportes del día.",
            "No puede administrar cuentas de Administrador ni cambiar la configuración crítica."),
        StaffRoles.Recepcionista => (
            "Agenda, clientes, cobros, caja, ventas y combos; consulta reportes operativos de citas.",
            "Sin acceso a usuarios, inventario ni reportes financieros globales."),
        StaffRoles.Barbero => (
            "Su agenda asignada, registro de atención e historial y comisiones propios.",
            "Sin acceso a clientes, caja, ventas, inventario, usuarios ni datos de otros barberos."),
        _ => ("Acceso restringido.", "Solicita al Administrador que revise tu cuenta.")
    };
}
