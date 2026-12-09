package edu.unev.barberia.controlador;
import edu.unev.barberia.App;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.service.CombosService;
import java.util.*;
import javafx.animation.*;
import javafx.beans.property.SimpleStringProperty;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import javafx.util.Duration;
public final class AtencionesCombosPane extends VBox {
 private final CombosService servicio=new CombosService();private final TableView<Map<String,Object>> tabla=new TableView<>();private final Label mensaje=new Label();private final Timeline reloj=new Timeline(new KeyFrame(Duration.seconds(10),e->cargar()));
 public AtencionesCombosPane(){super(12);FlowPane acciones=new FlowPane(8,8);for(String n:List.of("Iniciar","Completar","Actualizar")){Button b=new Button(n);b.setOnAction(e->{if(n.equals("Actualizar"))cargar();else cambiar(n.equals("Iniciar"));});acciones.getChildren().add(b);}for(String k:List.of("id","barbero","servicio","cantidad","estado","inicio","fin")){var c=new TableColumn<Map<String,Object>,String>(k);c.setCellValueFactory(v->new SimpleStringProperty(Objects.toString(v.getValue().get(k),"")));c.setPrefWidth(145);tabla.getColumns().add(c);}tabla.setPrefHeight(430);mensaje.setWrapText(true);getChildren().addAll(new Label("Servicios de combos cobrados · actualización cada 10 segundos"),acciones,mensaje,tabla);VBox.setVgrow(tabla,Priority.ALWAYS);reloj.setCycleCount(Animation.INDEFINITE);sceneProperty().addListener((o,a,b)->{if(b==null)reloj.stop();else reloj.play();});cargar();}
 private void cargar(){var s=App.session;if(s!=null)App.work(()->servicio.atenciones(s),v->tabla.getItems().setAll(v),mensaje);}
 private void cambiar(boolean inicio){var r=tabla.getSelectionModel().getSelectedItem();if(r==null){mensaje.setText("Seleccione una atención.");return;}long id=Store.id(r,"id");var s=App.session;App.work(()->{servicio.atencion(s,id,inicio);return true;},v->{cargar();mensaje.setText(inicio?"Atención iniciada.":"Atención completada.");},mensaje);}
}
