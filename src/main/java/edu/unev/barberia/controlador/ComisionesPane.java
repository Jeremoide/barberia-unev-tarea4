package edu.unev.barberia.controlador;

import edu.unev.barberia.App;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.service.ComisionesService;
import edu.unev.barberia.ui.Tema;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.*;
import javafx.beans.property.SimpleStringProperty;
import javafx.scene.control.*;
import javafx.scene.layout.*;

public final class ComisionesPane extends VBox {
  private final ComisionesService service=new ComisionesService();
  private final TableView<Map<String,Object>> tabla=new TableView<>();
  private final Label mensaje=new Label();
  private final DatePicker desde,hasta;
  public ComisionesPane(LocalDate f,LocalDate t) {
    super(12);desde=new DatePicker(f);hasta=new DatePicker(t);
    Label nota=new Label("Comisión sobre servicios cobrados. Si no hay porcentaje configurado se registra 0 %. Los cobros anteriores a esta función no se recalculan.");nota.setWrapText(true);
    FlowPane acciones=new FlowPane(8,8,new Label("Desde"),desde,new Label("Hasta"),hasta);
    Button actualizar=new Button("Actualizar");actualizar.setOnAction(e->cargar());acciones.getChildren().add(actualizar);
    if(App.session.admin()){Button configurar=new Button("Configurar porcentaje");configurar.setOnAction(e->configurar());acciones.getChildren().add(configurar);}
    for(String k:List.of("origen","barbero","servicio","fecha","fin_servicio","cobrado","porcentaje","comision")){
      var col=new TableColumn<Map<String,Object>,String>(k.replace('_',' '));col.setCellValueFactory(v->new SimpleStringProperty(Objects.toString(v.getValue().get(k),"—")));col.setPrefWidth(150);tabla.getColumns().add(col);
    }
    tabla.setPlaceholder(new Label("No hay servicios completados en el período."));tabla.setPrefHeight(430);mensaje.getStyleClass().add("message");mensaje.setWrapText(true);
    getChildren().addAll(nota,acciones,mensaje,tabla);VBox.setVgrow(tabla,Priority.ALWAYS);cargar();
  }
  private void cargar(){var s=App.session;LocalDate f=desde.getValue(),t=hasta.getValue();App.work(()->service.historial(s,f,t),rows->tabla.getItems().setAll(rows),mensaje);}
  private void configurar(){var sesion=App.session;App.work(()->service.configuracion(sesion),filas->{
    if(filas.isEmpty()){mensaje.setText("No hay barberos activos.");return;}
    Dialog<List<Object>> d=new Dialog<>();d.initOwner(App.window);d.setTitle("Porcentaje por barbero");d.getDialogPane().getStylesheets().add(getClass().getResource("/vistas/styles.css").toExternalForm());Tema.aplicar(d.getDialogPane());
    ComboBox<Map<String,Object>> selector=new ComboBox<>();selector.getItems().setAll(filas);
    selector.setCellFactory(v->celda());selector.setButtonCell(celda());TextField porcentaje=new TextField();porcentaje.setPromptText("0 a 100");
    selector.valueProperty().addListener((o,a,b)->porcentaje.setText(b==null || b.get("porcentaje")==null?"":b.get("porcentaje").toString()));
    Label error=new Label();error.setWrapText(true);error.getStyleClass().add("message");
    VBox box=new VBox(8,new Label("Barbero"),selector,new Label("Porcentaje sobre el servicio cobrado"),porcentaje);box.setPadding(new javafx.geometry.Insets(16));
    edu.unev.barberia.ui.Responsive.content(d,box,error,420,380);d.getDialogPane().getButtonTypes().addAll(ButtonType.OK,ButtonType.CANCEL);
    Button ok=(Button)d.getDialogPane().lookupButton(ButtonType.OK);error.textProperty().addListener((o,a,b)->{if(!b.equals("Procesando…"))ok.setDisable(false);});
    ok.addEventFilter(javafx.event.ActionEvent.ACTION,e->{e.consume();try {if(selector.getValue()==null)throw new IllegalArgumentException("Seleccione un barbero.");long id=Store.id(selector.getValue(),"id");BigDecimal p=new BigDecimal(porcentaje.getText());ok.setDisable(true);App.work(()->{service.configurar(sesion,id,p);return true;},x->{d.close();cargar();mensaje.setText("Porcentaje actualizado para próximos cobros.");},error);}catch(NumberFormatException ex){error.setText("Introduzca un porcentaje válido.");}catch(Exception ex){error.setText(App.friendly(ex));}});
    d.showAndWait();
  },mensaje);}
  private static ListCell<Map<String,Object>> celda(){return new ListCell<>(){protected void updateItem(Map<String,Object> r,boolean empty){super.updateItem(r,empty);setText(empty||r==null?null:Store.text(r,"nombre"));}};}
}
