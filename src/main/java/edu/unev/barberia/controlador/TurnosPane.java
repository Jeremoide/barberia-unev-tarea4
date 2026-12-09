package edu.unev.barberia.controlador;

import edu.unev.barberia.App;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.service.BarberiaService.Option;
import edu.unev.barberia.service.TurnosService;
import edu.unev.barberia.ui.Tema;
import java.util.*;
import javafx.animation.*;
import javafx.beans.property.SimpleStringProperty;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import javafx.util.Duration;

/** Cola visible por barbero; se actualiza mientras la pantalla permanece abierta. */
public final class TurnosPane extends VBox {
  private final TurnosService service=new TurnosService();
  private final TableView<Map<String,Object>> tabla=new TableView<>();
  private final Label mensaje=new Label();
  private int version;
  private final Timeline reloj=new Timeline(new KeyFrame(Duration.seconds(10), e->cargar()));
  public TurnosPane() {
    super(12);mensaje.setWrapText(true);mensaje.getStyleClass().add("message");
    getChildren().add(new Label("Orden de llegada por barbero · actualización cada 10 segundos"));
    FlowPane botones=new FlowPane(8,8);
    if(!App.session.barbero()) {botones.getChildren().add(boton("Registrar turno",this::registrar));botones.getChildren().add(boton("Cancelar turno",this::cancelar));}
    botones.getChildren().addAll(boton("Iniciar atención",this::iniciar),boton("Completar atención",this::completar),boton("Actualizar",this::cargar));
    getChildren().addAll(botones,mensaje,tabla);VBox.setVgrow(tabla,Priority.ALWAYS);tabla.setPrefHeight(430);
    for(String clave:List.of("id","cliente","barbero","servicio","creado","estado")) {
      var col=new TableColumn<Map<String,Object>,String>(clave.equals("creado")?"Llegada":clave);
      col.setCellValueFactory(v->new SimpleStringProperty(Objects.toString(v.getValue().get(clave),"")));col.setPrefWidth(150);tabla.getColumns().add(col);
    }
    tabla.setPlaceholder(new Label("No hay turnos en espera ni atenciones en curso."));
    reloj.setCycleCount(Animation.INDEFINITE);sceneProperty().addListener((o,a,b)->{if(b==null)reloj.stop();else reloj.play();});cargar();
  }
  private Button boton(String texto,Runnable op) {Button b=new Button(texto);b.setOnAction(e->{try{op.run();}catch(Exception ex){mensaje.setText(App.friendly(ex));}});return b;}
  private long id() {var r=tabla.getSelectionModel().getSelectedItem();if(r==null)throw new IllegalArgumentException("Seleccione un turno.");return Store.id(r,"id");}
  private void cargar() {int actual=++version;var sesion=App.session;if(sesion==null)return;App.work(()->service.listar(sesion),rows->{if(version==actual)tabla.getItems().setAll(rows);},mensaje);}
  private void registrar() {
    var sesion=App.session;
    App.work(()->Map.of("clientes",App.service.options(sesion,"clientes"),"empleados",App.service.options(sesion,"empleados"),"servicios",App.service.options(sesion,"servicios")),datos->{
      Dialog<List<Option>> d=new Dialog<>();d.initOwner(App.window);d.setTitle("Registrar turno");
      d.getDialogPane().getStylesheets().add(getClass().getResource("/vistas/styles.css").toExternalForm());Tema.aplicar(d.getDialogPane());
      ComboBox<Option> clientes=new ComboBox<>(),empleados=new ComboBox<>(),servicios=new ComboBox<>();
      clientes.getItems().setAll(datos.get("clientes"));empleados.getItems().setAll(datos.get("empleados"));servicios.getItems().setAll(datos.get("servicios"));
      Label error=new Label();error.setWrapText(true);error.getStyleClass().add("message");
      VBox box=new VBox(8,new Label("Cliente"),clientes,new Label("Barbero"),empleados,new Label("Servicio"),servicios);box.setPadding(new javafx.geometry.Insets(16));
      edu.unev.barberia.ui.Responsive.content(d,box,error,420,380);d.getDialogPane().getButtonTypes().addAll(ButtonType.OK,ButtonType.CANCEL);
      Button ok=(Button)d.getDialogPane().lookupButton(ButtonType.OK);
      error.textProperty().addListener((o,a,b)->{if(!b.equals("Procesando…"))ok.setDisable(false);});
      ok.addEventFilter(javafx.event.ActionEvent.ACTION,e->{e.consume();
        if(clientes.getValue()==null||empleados.getValue()==null||servicios.getValue()==null){error.setText("Seleccione cliente, barbero y servicio.");return;}
        long cliente=clientes.getValue().id(),empleado=empleados.getValue().id(),servicio=servicios.getValue().id();ok.setDisable(true);
        App.work(()->service.registrar(sesion,cliente,empleado,servicio),r->{d.close();cargar();mensaje.setText("Turno registrado.");},error);
      });
      d.showAndWait();
    },mensaje);
  }
  private void iniciar(){long id=id();var s=App.session;App.work(()->service.iniciar(s,id),v->{cargar();mensaje.setText("Atención iniciada.");},mensaje);}
  private void cancelar(){long id=id();var s=App.session;App.work(()->{service.cancelar(s,id);return true;},v->{cargar();mensaje.setText("Turno cancelado.");},mensaje);}
  private void completar(){var r=tabla.getSelectionModel().getSelectedItem();if(r==null || r.get("cita_id")==null)throw new IllegalArgumentException("Seleccione una atención iniciada.");long cita=Store.id(r,"cita_id");var s=App.session;App.work(()->{App.service.status(s,cita,true);return true;},v->{cargar();mensaje.setText("Atención completada. Puede cobrarse desde Citas.");},mensaje);}
}
