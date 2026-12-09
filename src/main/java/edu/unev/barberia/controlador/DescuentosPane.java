package edu.unev.barberia.controlador;

import edu.unev.barberia.App;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.service.DescuentosService;
import java.util.*;
import javafx.animation.*;
import javafx.beans.property.SimpleStringProperty;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import javafx.util.Duration;

public final class DescuentosPane extends VBox {
 private final DescuentosService service=new DescuentosService();
 private final TableView<Map<String,Object>> tabla=new TableView<>();private final Label mensaje=new Label();private int version;
 private final Timeline reloj=new Timeline(new KeyFrame(Duration.seconds(10),e->cargar()));
 public DescuentosPane(){super(12);Label info=new Label("Las solicitudes caducan a los 30 minutos y solo sirven para la venta y el carrito aprobados.");info.setWrapText(true);mensaje.getStyleClass().add("message");
  FlowPane acciones=new FlowPane(8,8);if(App.session.supervisor()){acciones.getChildren().addAll(boton("Aprobar",true),boton("Rechazar",false));}
  Button actualizar=new Button("Actualizar");actualizar.setOnAction(e->cargar());acciones.getChildren().add(actualizar);
  for(String k:List.of("id","solicitante","cliente","detalle","subtotal","monto","estado","expira")){var col=new TableColumn<Map<String,Object>,String>(k);col.setCellValueFactory(v->new SimpleStringProperty(Objects.toString(v.getValue().get(k),"")));col.setPrefWidth(k.equals("detalle")?300:140);tabla.getColumns().add(col);}
  tabla.setPrefHeight(430);tabla.setPlaceholder(new Label("No hay solicitudes."));getChildren().addAll(info,acciones,mensaje,tabla);VBox.setVgrow(tabla,Priority.ALWAYS);
  reloj.setCycleCount(Animation.INDEFINITE);sceneProperty().addListener((o,a,b)->{if(b==null)reloj.stop();else reloj.play();});cargar();
 }
 private Button boton(String texto,boolean aprobado){Button b=new Button(texto);b.setOnAction(e->{var row=tabla.getSelectionModel().getSelectedItem();if(row==null){mensaje.setText("Seleccione una solicitud.");return;}long id=Store.id(row,"id");var sesion=App.session;App.work(()->{service.resolver(sesion,id,aprobado);return true;},v->{cargar();mensaje.setText(aprobado?"Solicitud aprobada.":"Solicitud rechazada.");},mensaje);});return b;}
 private void cargar(){int actual=++version;var sesion=App.session;if(sesion==null)return;App.work(()->service.listar(sesion),rows->{if(actual==version)tabla.getItems().setAll(rows);},mensaje);}
}
