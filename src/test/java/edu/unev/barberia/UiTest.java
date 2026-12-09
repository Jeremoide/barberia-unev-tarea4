package edu.unev.barberia;

import static org.junit.jupiter.api.Assertions.*;

import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Totp;
import java.nio.file.*;
import java.util.concurrent.*;
import java.util.function.*;
import javafx.application.Platform;
import javafx.embed.swing.SwingFXUtils;
import javafx.scene.*;
import javafx.scene.control.*;
import javafx.scene.image.*;
import javafx.stage.*;
import javax.imageio.ImageIO;
import org.junit.jupiter.api.*;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;

@EnabledIfEnvironmentVariable(named = "BARBERIA_UI", matches = "true")
@EnabledIfEnvironmentVariable(named = "BARBERIA_DB_TEST", matches = "true")
@org.junit.jupiter.api.extension.ExtendWith(TestDatabaseGuard.class)
class UiTest {
  static Path images = Path.of(System.getProperty("barberia.evidenceDir", "target/evidencias"));

  static <T> T fx(Callable<T> c) throws Exception {
    FutureTask<T> task = new FutureTask<>(c);
    Platform.runLater(task);
    return task.get(15, TimeUnit.SECONDS);
  }

  static void waitFor(Callable<Boolean> condition) throws Exception {
    long end = System.nanoTime() + TimeUnit.SECONDS.toNanos(20);
    while (System.nanoTime() < end) {
      if (fx(condition)) return;
      Thread.sleep(100);
    }
    fail("La interfaz no completó la operación.");
  }

  static Button button(Parent root, String name) {
    return root.lookupAll(".button").stream()
        .filter(n -> n instanceof Button b && b.getText().equals(name))
        .map(n -> (Button) n)
        .findFirst()
        .orElseThrow(() -> new IllegalArgumentException("Botón no encontrado: " + name));
  }

  static boolean rootVisible(String id) throws Exception {
    return fx(() -> root().lookup(id).isVisible());
  }

  static Parent root() {
    return App.window.getScene().getRoot();
  }

  static void click(String name) throws Exception {
    fx(() -> {
      button(root(), name).fire();
      return null;
    });
  }

  static void size(int w, int h) throws Exception {
    fx(() -> {
      Stage s = App.window;
      s.setWidth(w + s.getWidth() - s.getScene().getWidth());
      s.setHeight(h + s.getHeight() - s.getScene().getHeight());
      return null;
    });
    Thread.sleep(180);
    fx(() -> {
      Stage st = App.window;
      st.setWidth(st.getWidth() + w - st.getScene().getWidth());
      st.setHeight(st.getHeight() + h - st.getScene().getHeight());
      return null;
    });
    Thread.sleep(100);
  }

  static void shot(String name) throws Exception {
    fx(() -> {
      root().applyCss();
      root().layout();
      Files.createDirectories(images);
      WritableImage im = App.window.getScene().snapshot(null);
      ImageIO.write(
          SwingFXUtils.fromFXImage(im, null), "png", images.resolve(name + ".png").toFile());
      return null;
    });
  }

  static Stage modal(String title) throws Exception {
    waitFor(() -> Window.getWindows().stream().anyMatch(w ->
        w instanceof Stage st && st != App.window && st.isShowing() && st.getTitle().contains(title)));
    return fx(() -> (Stage) Window.getWindows().stream().filter(w ->
        w instanceof Stage st && st != App.window && st.isShowing() && st.getTitle().contains(title))
        .findFirst().orElseThrow());
  }

  static Control campo(Stage modal, String label) {
    return (Control) modal.getScene().getRoot().lookupAll(".label").stream()
        .filter(n -> n instanceof Label l && label.equals(l.getText()) && l.getLabelFor() != null)
        .map(n -> ((Label)n).getLabelFor()).findFirst().orElseThrow();
  }

  static Stage abrirCrear(String modulo, String title) throws Exception {
    size(1000, 700);
    click(modulo);
    waitFor(() -> ((Label)root().lookup("#titulo")).getText().equals(modulo)
        && root().lookupAll(".button").stream().anyMatch(n -> n instanceof Button b && b.getText().equals("Crear")));
    size(412, 550);
    Platform.runLater(() -> button(root(), "Crear").fire());
    Stage st = modal(title);
    fx(() -> { assertTrue(st.getWidth() <= 430, "El formulario excede la ventana estrecha"); return null; });
    return st;
  }

  static void guardar(Stage modal) throws Exception {
    fx(() -> { button(modal.getScene().getRoot(), "Guardar").fire(); return null; });
    waitFor(() -> !modal.isShowing());
  }

  @Test
  void flujoRealYCapturas() throws Exception {
    CountDownLatch start = new CountDownLatch(1);
    Platform.startup(start::countDown);
    assertTrue(start.await(10, TimeUnit.SECONDS));
    // Enrollment is intentionally reset for the academic prueba account, so the owner can enroll
    // after tests.
    try (var c = Database.connection()) {
      long encargadoRole=Store.id(Store.one(c,"SELECT id FROM roles WHERE nombre='ENCARGADO'"),"id");
      Store.insert(c,"INSERT INTO usuarios(nombre,usuario,correo,password_hash,rol_id,activo) VALUES (?,?,?,?,?,1)",
          "Encargado Prueba","encargado.prueba","encargado.prueba@example.com",
          org.mindrot.jbcrypt.BCrypt.hashpw("EncargadoPrueba2026!", org.mindrot.jbcrypt.BCrypt.gensalt(10)),encargadoRole);
      Store.update(
          c,
          "DELETE FROM usuario_2fa WHERE usuario_id IN (SELECT id FROM usuarios WHERE usuario IN"
              + " ('admin.prueba','recepcion.prueba','barbero.prueba'))");
      Store.update(
          c,
          "UPDATE usuarios SET fallos=0,bloqueado_hasta=NULL WHERE usuario IN"
              + " ('admin.prueba','recepcion.prueba','barbero.prueba')");
    }
    try {
      fx(() -> {
        new App().start(new Stage());
        return null;
      });
      if (fx(() -> root().getStyleClass().contains("tema-claro"))) click("Modo oscuro");
      for (int[] dim : new int[][] {{1366, 768}, {1024, 768}, {768, 1024}, {412, 915}}) {
        size(dim[0], dim[1]);
        shot("login_" + dim[0] + "x" + dim[1]);
      }
      assertFalse(fx(() -> root().getStyleClass().contains("tema-claro")));
      click("Modo claro");
      assertTrue(fx(() -> root().getStyleClass().contains("tema-claro")));
      shot("login_claro");
      click("Modo oscuro");
      assertFalse(fx(() -> root().getStyleClass().contains("tema-claro")));
      click("Modo claro");
      fx(() -> {
        ((TextField) root().lookup("#usuario")).setText("admin.prueba");
        ((PasswordField) root().lookup("#clave"))
            .setText(Database.option("prueba.admin.password", ""));
        return null;
      });
      click("Continuar con verificación");
      waitFor(() -> App.challenge != null && root().lookup("#codigo") != null);
      assertNull(App.session);
      String secret = App.challenge.secret();
      assertNotNull(secret);
      fx(() -> {
        ((TextField) root().lookup("#secreto")).setText("Secreto y QR omitidos de la evidencia");
        root().lookup("#qr").setVisible(false);
        return null;
      });
      shot("verificacion_2fa_sin_secretos");
      fx(() -> {
        ((TextField) root().lookup("#secreto")).setText(secret);
        root().lookup("#qr").setVisible(true);
        return null;
      });
      fx(() -> {
        ((TextField) root().lookup("#codigo"))
            .setText(Totp.code(secret, java.time.Instant.now().getEpochSecond() / 30));
        return null;
      });
      click("Verificar e ingresar");
      waitFor(() -> App.session != null && root().lookupAll(".card").size() == 4);
      assertTrue(fx(() -> root().getStyleClass().contains("tema-claro")));
      click("Modo oscuro");
      for (int[] dim : new int[][] {{1366, 768}, {1024, 768}, {768, 1024}, {412, 915}}) {
        size(dim[0], dim[1]);
        shot("dashboard_" + dim[0] + "x" + dim[1]);
      }
      new edu.unev.barberia.service.ReportService()
          .export(
              App.session,
              java.time.LocalDate.now().minusDays(20),
              java.time.LocalDate.now().plusDays(7),
              images.resolve("Reporte_Prueba_Administrador.xlsx"));
      size(1366, 768);
      click("Modo claro");
      assertTrue(fx(() -> root().getStyleClass().contains("tema-claro")));
      shot("dashboard_claro");
      click("Modo oscuro");
      click("Clientes");
      waitFor(() ->
          root().lookup(".table-view") != null
              && ((TableView<?>) root().lookup(".table-view")).getItems().size() >= 8);
      for (int[] dim : new int[][] {{1366, 768}, {1024, 768}, {768, 1024}, {412, 915}}) {
        size(dim[0], dim[1]);
        shot("clientes_" + dim[0] + "x" + dim[1]);
      }
      size(1366, 768);
      // showAndWait runs a nested event loop: queue the click without waiting for the modal to
      // close.
      Platform.runLater(() -> button(root(), "Crear").fire());
      waitFor(() ->
          Window.getWindows().stream()
              .anyMatch(
                  w -> w instanceof Stage s && s.isShowing() && s.getTitle().contains("Nuevo")));
      Stage modal =
          fx(() ->
              (Stage)
                  Window.getWindows().stream()
                      .filter(w ->
                          w instanceof Stage s && s.isShowing() && s.getTitle().contains("Nuevo"))
                      .findFirst()
                      .orElseThrow());
      fx(() -> {
        button(modal.getScene().getRoot(), "Guardar").fire();
        return null;
      });
      waitFor(() -> ((Label) modal.getScene().lookup("#error")).getText().contains("obligatorio"));
      fx(() -> {
        WritableImage im = modal.getScene().snapshot(null);
        ImageIO.write(
            SwingFXUtils.fromFXImage(im, null),
            "png",
            images.resolve("modal_validacion.png").toFile());
        button(modal.getScene().getRoot(), "Cancelar").fire();
        return null;
      });
      shot("clientes_final");
      // Cada formulario se abre, valida y guarda en la base aislada a tamaño estrecho.
      String tag="ui"+Long.toString(System.nanoTime(),36);
      Stage cliente = abrirCrear("Clientes", "Nuevo Clientes");
      fx(() -> { ((TextField)campo(cliente,"Nombre completo")).setText(tag);
        ((TextField)campo(cliente,"Teléfono")).setText("8095550987"); return null; });
      guardar(cliente);
      try(var c=Database.connection()) { assertNotNull(Store.one(c,"SELECT id FROM clientes WHERE nombre=?",tag)); Store.update(c,"DELETE FROM clientes WHERE nombre=?",tag); }

      Stage servicio = abrirCrear("Servicios", "Nuevo Servicios");
      fx(() -> { ((TextField)campo(servicio,"Nombre del servicio")).setText(tag);
        ((TextField)campo(servicio,"Precio RD$")).setText("300");
        ((TextField)campo(servicio,"Duración en minutos")).setText("30");
        ((ComboBox<?>)campo(servicio,"Categoría")).getSelectionModel().selectFirst(); return null; });
      guardar(servicio);
      try(var c=Database.connection()) { assertNotNull(Store.one(c,"SELECT id FROM servicios WHERE nombre=?",tag)); Store.update(c,"DELETE FROM servicios WHERE nombre=?",tag); }

      Stage cita = abrirCrear("Citas", "Nuevo Citas");
      java.time.LocalDate citaDia=java.time.LocalDate.now().plusWeeks(60).with(java.time.temporal.TemporalAdjusters.next(java.time.DayOfWeek.MONDAY));
      fx(() -> { for(String label : java.util.List.of("Cliente","Barbero","Servicio"))
          ((ComboBox<?>)campo(cita,label)).getSelectionModel().selectFirst();
        ((DatePicker)campo(cita,"Fecha")).setValue(citaDia);
        ((TextField)campo(cita,"Hora (HH:mm)")).setText("10:00"); return null; });
      guardar(cita);
      try(var c=Database.connection()) { var r=Store.one(c,"SELECT id FROM citas WHERE fecha=? ORDER BY id DESC LIMIT 1",citaDia.atTime(10,0)); assertNotNull(r); Store.update(c,"DELETE FROM citas WHERE id=?",r.get("id")); }

      Stage usuario = abrirCrear("Usuarios", "Nuevo Usuarios");
      fx(() -> { ((TextField)campo(usuario,"Nombre completo")).setText(tag);
        ((TextField)campo(usuario,"Usuario")).setText(tag);
        ((TextField)campo(usuario,"Correo electrónico")).setText(tag+"@example.com");
        ((PasswordField)campo(usuario,"Contraseña (vacía conserva la actual)")).setText("ClavePrueba123!");
        ((ComboBox<?>)campo(usuario,"Rol")).getSelectionModel().selectFirst(); return null; });
      guardar(usuario);
      try(var c=Database.connection()) { assertNotNull(Store.one(c,"SELECT id FROM usuarios WHERE usuario=?",tag)); Store.update(c,"DELETE FROM usuarios WHERE usuario=?",tag); }
      size(1366,768);
      String comboNombre="Combo "+tag;
      long comboId=new edu.unev.barberia.service.CombosService().crear(App.session,comboNombre,
          new java.math.BigDecimal("100"),java.util.List.of(),java.util.List.of(new edu.unev.barberia.service.CombosService.Item(1,1)));
      click("Combos");
      waitFor(() -> root().lookup(".table-view") instanceof TableView<?> tabla && tabla.getItems().stream()
          .anyMatch(row -> row instanceof java.util.Map<?,?> mapa && comboNombre.equals(mapa.get("nombre"))));
      fx(() -> { @SuppressWarnings("unchecked") TableView<java.util.Map<String,Object>> t=(TableView<java.util.Map<String,Object>>)root().lookup(".table-view");
        t.getSelectionModel().select(t.getItems().stream().filter(row->comboNombre.equals(row.get("nombre"))).findFirst().orElseThrow()); return null; });
      Platform.runLater(() -> button(root(),"Editar combo").fire());
      Stage comboModal=modal("Editar combo");
      fx(() -> {assertEquals(comboNombre,((TextField)comboModal.getScene().lookup("#comboNombre")).getText());
        assertEquals(1,((ListView<?>)comboModal.getScene().lookup("#comboComponentes")).getItems().size());
        ((TextField)comboModal.getScene().lookup("#comboNombre")).setText(comboNombre+" editado");
        ((Button)((DialogPane)comboModal.getScene().getRoot()).lookupButton(ButtonType.OK)).fire(); return null;});
      waitFor(() -> !comboModal.isShowing());
      try(var c=Database.connection()) {assertEquals(comboNombre+" editado",Store.text(Store.one(c,"SELECT nombre FROM combos WHERE id=?",comboId),"nombre"));
        Store.update(c,"DELETE FROM combo_servicios WHERE combo_id=?",comboId);Store.update(c,"DELETE FROM combos WHERE id=?",comboId);}
      for (String module :
          java.util.List.of(
              "Turnos",
              "Comisiones",
              "Descuentos",
              "Combos",
              "Atenciones",
              "Inventario",
              "Lotes",
              "Compras",
              "Ventas",
              "Caja",
              "Fidelización",
              "Recordatorios",
              "Equipo",
              "Horarios",
              "Auditoría",
              "Reportes")) {
        click(module);
        waitFor(() -> ((Label) root().lookup("#titulo")).getText().equals(module));
        Thread.sleep(250);
        shot("v3_" + module.replace('í', 'i').replace('ó', 'o'));
      }
      click("Inventario");
      Thread.sleep(300);
      size(412,550);
      Platform.runLater(() -> button(root(), "＋ Nuevo producto").fire());
      waitFor(() ->
          Window.getWindows().stream()
              .anyMatch(w ->
                  w instanceof Stage st
                      && st.isShowing()
                      && st.getTitle().contains("Nuevo producto")));
      Stage productModal =
          fx(() ->
              (Stage)
                  Window.getWindows().stream()
                      .filter(w ->
                          w instanceof Stage st
                              && st.isShowing()
                              && st.getTitle().contains("Nuevo producto"))
                      .findFirst()
                      .orElseThrow());
      fx(() -> {
        assertTrue(productModal.getWidth() <= 430, "El formulario de producto excede la ventana estrecha");
        button(productModal.getScene().getRoot(), "Guardar").fire();
        return null;
      });
      Thread.sleep(200);
      fx(() -> {
        assertTrue(
            productModal.getScene().getRoot().lookupAll(".label").stream()
                .anyMatch(n -> n instanceof Label l && l.getText().contains("Complete")));
        WritableImage im = productModal.getScene().snapshot(null);
        ImageIO.write(
            SwingFXUtils.fromFXImage(im, null),
            "png",
            images.resolve("v3_modal_producto.png").toFile());
        ((TextField)campo(productModal,"Código único")).setText(tag);
        ((TextField)campo(productModal,"Nombre")).setText(tag);
        ((TextField)campo(productModal,"Categoría")).setText("Prueba");
        ((TextField)campo(productModal,"Precio de venta")).setText("120");
        return null;
      });
      guardar(productModal);
      try(var c=Database.connection()) { assertNotNull(Store.one(c,"SELECT id FROM productos WHERE codigo=?",tag)); Store.update(c,"DELETE FROM productos WHERE codigo=?",tag); }

      size(1366,768);
      click("Ventas");
      Thread.sleep(300);
      Platform.runLater(() -> button(root(), "＋ Nueva venta").fire());
      waitFor(() ->
          Window.getWindows().stream()
              .anyMatch(w ->
                  w instanceof Stage st
                      && st.isShowing()
                      && st.getTitle().startsWith("Punto de venta")));
      Stage cartModal =
          fx(() ->
              (Stage)
                  Window.getWindows().stream()
                      .filter(w ->
                          w instanceof Stage st
                              && st.isShowing()
                              && st.getTitle().startsWith("Punto de venta"))
                      .findFirst()
                      .orElseThrow());
      Thread.sleep(400);
      fx(() -> {
        for (Node node : cartModal.getScene().getRoot().lookupAll(".combo-box"))
          if (node instanceof ComboBox<?> combo
              && combo.getItems().stream().findFirst().orElse(null)
                  instanceof edu.unev.barberia.service.BarberiaService.Option)
            combo.getSelectionModel().selectFirst();
        button(cartModal.getScene().getRoot(), "Añadir al carrito").fire();
        return null;
      });
      fx(() -> {
        assertTrue(
            cartModal.getScene().getRoot().lookupAll(".list-view").stream()
                .anyMatch(n -> n instanceof ListView<?> list && list.getItems().size() == 1));
        WritableImage im = cartModal.getScene().snapshot(null);
        ImageIO.write(
            SwingFXUtils.fromFXImage(im, null), "png", images.resolve("v3_carrito.png").toFile());
        cartModal.close();
        return null;
      });
      for (String role : new String[] {"encargado", "recepcion", "barbero"}) {
        click("Cerrar sesión");
        waitFor(() -> root().lookup("#usuario") != null && root().lookup("#clave") != null);
        fx(() -> {
          ((TextField) root().lookup("#usuario")).setText(role + ".prueba");
          ((PasswordField) root().lookup("#clave"))
              .setText(role.equals("encargado") ? "EncargadoPrueba2026!" :
                  Database.option("prueba." + role + ".password", ""));
          return null;
        });
        click("Continuar con verificación");
        waitFor(() -> App.challenge != null && root().lookup("#codigo") != null);
        String key = App.challenge.secret();
        assertNotNull(key);
        fx(() -> {
          ((TextField) root().lookup("#codigo"))
              .setText(Totp.code(key, java.time.Instant.now().getEpochSecond() / 30));
          return null;
        });
        click("Verificar e ingresar");
        waitFor(() -> App.session != null && root().lookupAll(".card").size() == 4);
        size(1366, 768);
        shot("rol_" + role);
        if (role.equals("encargado")) assertTrue(rootVisible("#usuarios"));
        else assertFalse(rootVisible("#usuarios"));
        assertFalse(rootVisible("#accesosButton"));
        if (role.equals("barbero")) assertFalse(rootVisible("#clientesButton"));
      }
    } finally {
      fx(() -> {
        App.window.close();
        Platform.exit();
        return null;
      });
      try (var c = Database.connection()) {
        Store.update(c,"DELETE FROM acceso_log WHERE usuario='encargado.prueba'");
        Store.update(c,"DELETE FROM usuario_2fa WHERE usuario_id IN (SELECT id FROM usuarios WHERE usuario='encargado.prueba')");
        Store.update(c,"DELETE FROM usuarios WHERE usuario='encargado.prueba'");
        Store.update(
            c,
            "DELETE FROM usuario_2fa WHERE usuario_id IN (SELECT id FROM usuarios WHERE usuario IN"
                + " ('admin.prueba','recepcion.prueba','barbero.prueba'))");
        Store.update(
            c,
            "UPDATE usuarios SET fallos=0,bloqueado_hasta=NULL WHERE usuario IN"
                + " ('admin.prueba','recepcion.prueba','barbero.prueba')");
      }
      Database.close();
    }
  }
}
