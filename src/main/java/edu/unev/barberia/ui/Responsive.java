package edu.unev.barberia.ui;

import edu.unev.barberia.App;
import javafx.geometry.Rectangle2D;
import javafx.scene.control.Dialog;
import javafx.scene.control.ScrollPane;
import javafx.scene.control.Label;
import javafx.scene.layout.VBox;
import javafx.scene.Node;
import javafx.stage.Screen;

/** Ajustes compartidos para mantener disponibles los controles de los diálogos. */
public final class Responsive {
  private Responsive() {}

  public static void content(Dialog<?> dialog, Node content, double width, double height) {
    ScrollPane scroll = new ScrollPane(content);
    dialogScroll(dialog, scroll, width, height);
    dialog.getDialogPane().setContent(scroll);
  }

  public static void content(Dialog<?> dialog, Node content, Label error, double width, double height) {
    ScrollPane scroll = new ScrollPane(content);
    dialogScroll(dialog, scroll, width, height);
    dialog.getDialogPane().setContent(new VBox(6, scroll, error));
  }

  public static void dialogScroll(Dialog<?> dialog, ScrollPane scroll, double width, double height) {
    Rectangle2D screen = Screen.getScreensForRectangle(App.window.getX(), App.window.getY(),
        App.window.getWidth(), App.window.getHeight()).stream().findFirst()
        .orElse(Screen.getPrimary()).getVisualBounds();
    double availableWidth = Math.min(screen.getWidth(), App.window.getWidth());
    double availableHeight = Math.min(screen.getHeight(), App.window.getHeight());
    scroll.setMinWidth(0);
    scroll.setMinHeight(80);
    scroll.setPrefViewportWidth(Math.max(220, Math.min(width, availableWidth - 90)));
    scroll.setPrefViewportHeight(Math.max(100, Math.min(height, availableHeight - 230)));
    scroll.setFitToWidth(true);
    dialog.setResizable(true);
  }
}
