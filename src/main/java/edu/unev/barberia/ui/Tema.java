package edu.unev.barberia.ui;

import java.util.prefs.Preferences;
import javafx.scene.Parent;
import javafx.scene.Scene;
import javafx.scene.control.DialogPane;

/** Preferencia visual local, compartida por ventanas y diálogos. */
public final class Tema {
  private static final Preferences PREFS = Preferences.userNodeForPackage(Tema.class);
  private static boolean claro = leer();
  private Tema() {}
  private static boolean leer() {
    try { return PREFS.getBoolean("tema.claro", false); }
    catch (SecurityException | IllegalStateException ex) { return false; }
  }
  public static boolean claro() { return claro; }
  public static void alternar(Scene escena) {
    claro = !claro;
    try { PREFS.putBoolean("tema.claro", claro); } catch (SecurityException | IllegalStateException ignored) { }
    aplicar(escena.getRoot());
  }
  public static void aplicar(Parent root) {
    root.getStyleClass().remove("tema-claro");
    if (claro) root.getStyleClass().add("tema-claro");
  }
  public static void aplicar(DialogPane dialogo) { aplicar((Parent) dialogo); }
  public static String textoBoton() { return claro ? "Modo oscuro" : "Modo claro"; }
}
