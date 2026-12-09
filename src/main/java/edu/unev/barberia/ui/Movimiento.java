package edu.unev.barberia.ui;

import javafx.animation.FadeTransition;
import javafx.animation.Interpolator;
import javafx.animation.ScaleTransition;
import javafx.scene.Node;
import javafx.scene.Scene;
import javafx.scene.control.ButtonBase;
import javafx.scene.input.MouseEvent;
import javafx.util.Duration;

/** Transiciones cortas de entrada e interacción, sin bloquear las operaciones. */
public final class Movimiento {
  private Movimiento() {}
  public static void instalar(Scene scene) {
    if (Boolean.getBoolean("barberia.reducirMovimiento")) return;
    scene.addEventFilter(MouseEvent.MOUSE_ENTERED_TARGET, e -> {
      if (e.getTarget() instanceof ButtonBase boton && !boton.isDisabled()) escalar(boton, 1.025);
    });
    scene.addEventFilter(MouseEvent.MOUSE_EXITED_TARGET, e -> {
      if (e.getTarget() instanceof ButtonBase boton) escalar(boton, 1.0);
    });
  }
  private static void escalar(Node node, double escala) {
    ScaleTransition animacion = new ScaleTransition(Duration.millis(150), node);
    animacion.setToX(escala); animacion.setToY(escala);
    animacion.setInterpolator(Interpolator.EASE_BOTH); animacion.play();
  }
  public static void aparecer(Node node) {
    if (Boolean.getBoolean("barberia.reducirMovimiento")) return;
    FadeTransition animacion = new FadeTransition(Duration.millis(180), node);
    animacion.setFromValue(0.82); animacion.setToValue(1.0);
    animacion.setInterpolator(Interpolator.EASE_OUT); animacion.play();
  }
}
