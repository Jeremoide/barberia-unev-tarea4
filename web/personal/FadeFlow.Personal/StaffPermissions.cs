namespace FadeFlow.Personal;

public sealed record StaffRolePolicy(int Level, string Role, string Summary,
    string Permissions, string Restrictions);

/// <summary>
/// Central policy for the staff portal. UI navigation and server-side services
/// must use the same policy so hidden links are never the only access control.
/// </summary>
public static class StaffPermissions
{
    public static IReadOnlyList<StaffRolePolicy> RoleHierarchy { get; } = Array.AsReadOnly(
    new StaffRolePolicy[]
    {
        new(1, StaffRoles.Administrador,
            "Autoridad máxima sobre la operación, las cuentas y la configuración global.",
            "Gestiona agenda, turnos, clientes, servicios, combos, inventario, caja, ventas, comisiones y reportes; crea y administra cuentas y roles, configura precios y comisiones, y consulta la auditoría.",
            "Las bajas y anulaciones de registros con historial conservan la trazabilidad y quedan auditadas."),
        new(2, StaffRoles.Encargado,
            "Responsable de la operación diaria de la barbería.",
            "Gestiona citas, turnos, clientes, servicios, combos e inventario; supervisa al personal, aprueba descuentos especiales, gestiona cierres de caja y consulta reportes operativos y ventas del día.",
            "No puede ver ni modificar cuentas de Administrador, crear o elevar cuentas al rol Encargado, cambiar configuraciones de seguridad o arquitectura, ni alterar precios base o comisiones globales."),
        new(3, StaffRoles.Recepcionista,
            "Responsable de agenda, recepción de clientes y cobros.",
            "Gestiona agenda y turnos por llegada, registra y edita clientes, consulta disponibilidad y precios, y cobra servicios, combos y productos.",
            "No accede a gestión de usuarios, ajustes de inventario ni reportes financieros globales."),
        new(4, StaffRoles.Barbero,
            "Acceso de trabajo limitado a sus servicios y resultados personales.",
            "Consulta su agenda y turnos asignados, inicia y finaliza sus atenciones y revisa su historial y comisiones personales.",
            "No accede a caja general, precios, inventario, administración de clientes ni a ingresos o comisiones de otros barberos.")
    });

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

    public static (string Summary, string Restriction) HomeScope(string role)
    {
        var policy = RoleHierarchy.FirstOrDefault(x => x.Role == role);
        return policy is null
            ? ("Acceso restringido.", "Solicita al Administrador que revise tu cuenta.")
            : (policy.Summary, policy.Restrictions);
    }
}
