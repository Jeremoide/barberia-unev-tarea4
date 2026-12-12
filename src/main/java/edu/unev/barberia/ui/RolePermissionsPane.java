package edu.unev.barberia.ui;

import java.util.List;
import javafx.scene.control.Label;
import javafx.scene.layout.VBox;

/** Visible summary of the four operational roles; authorization remains enforced by services. */
public final class RolePermissionsPane extends VBox {
  private record Policy(int level, String role, String summary, String permissions, String limits) {}

  private static final List<Policy> POLICIES = List.of(
      new Policy(1, "Administrador",
          "Autoridad máxima sobre la operación, las cuentas y la configuración global.",
          "Gestiona agenda, turnos, clientes, servicios, combos, inventario, caja, ventas, comisiones y reportes; crea cuentas y asigna roles, configura precios y comisiones, y consulta la auditoría.",
          "Las bajas y anulaciones de registros con historial conservan la trazabilidad y quedan auditadas."),
      new Policy(2, "Encargado",
          "Responsable de la operación diaria de la barbería.",
          "Gestiona citas, turnos, clientes, servicios, combos e inventario; supervisa al personal, aprueba descuentos especiales, gestiona cierres de caja y consulta reportes operativos y ventas del día.",
          "No puede ver ni modificar cuentas de Administrador, crear o elevar cuentas al rol Encargado, cambiar configuraciones de seguridad o arquitectura, ni alterar precios base o comisiones globales."),
      new Policy(3, "Recepcionista",
          "Responsable de agenda, recepción de clientes y cobros.",
          "Gestiona agenda y turnos por llegada, registra y edita clientes, consulta disponibilidad y precios, y cobra servicios, combos y productos.",
          "No accede a gestión de usuarios, ajustes de inventario ni reportes financieros globales."),
      new Policy(4, "Barbero",
          "Acceso de trabajo limitado a sus servicios y resultados personales.",
          "Consulta su agenda y turnos asignados, inicia y finaliza sus atenciones y revisa su historial y comisiones personales.",
          "No accede a caja general, precios, inventario, administración de clientes ni a ingresos o comisiones de otros barberos."));

  public RolePermissionsPane() {
    setSpacing(14);
    Label intro = new Label(
        "Los permisos se validan en cada operación. El contenido de esta página informa el alcance de cada cuenta; no reemplaza los controles de acceso del sistema.");
    intro.setWrapText(true);
    intro.getStyleClass().add("muted");
    intro.setMaxWidth(Double.MAX_VALUE);
    getChildren().add(intro);
    for (Policy policy : POLICIES) getChildren().add(card(policy));
  }

  private static VBox card(Policy policy) {
    Label level = new Label("NIVEL " + policy.level());
    level.getStyleClass().add("muted");
    Label title = new Label(policy.role());
    title.getStyleClass().add("subtitle");
    Label summary = wrapped(policy.summary());
    Label allowedTitle = new Label("Puede");
    allowedTitle.getStyleClass().add("nav-section");
    Label permissions = wrapped(policy.permissions());
    Label limitsTitle = new Label("Límites del rol");
    limitsTitle.getStyleClass().add("nav-section");
    Label limits = wrapped(policy.limits());
    VBox card = new VBox(8, level, title, summary, allowedTitle, permissions, limitsTitle, limits);
    card.getStyleClass().add("card");
    card.setMaxWidth(Double.MAX_VALUE);
    return card;
  }

  private static Label wrapped(String text) {
    Label label = new Label(text);
    label.setWrapText(true);
    label.setMaxWidth(Double.MAX_VALUE);
    return label;
  }
}
