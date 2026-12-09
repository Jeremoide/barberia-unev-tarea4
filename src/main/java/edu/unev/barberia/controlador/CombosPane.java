package edu.unev.barberia.controlador;

import edu.unev.barberia.App;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.service.BarberiaService.Option;
import edu.unev.barberia.service.CombosService;
import edu.unev.barberia.service.EnterpriseService;
import edu.unev.barberia.ui.Tema;
import java.math.BigDecimal;
import java.util.*;
import javafx.beans.property.SimpleStringProperty;
import javafx.scene.control.*;
import javafx.scene.layout.*;

public final class CombosPane extends VBox {
 private final CombosService service=new CombosService();
 private final TableView<Map<String,Object>> tabla=new TableView<>();
 private final Label mensaje=new Label();
 public CombosPane(){super(12);mensaje.setWrapText(true);mensaje.getStyleClass().add("message");FlowPane acciones=new FlowPane(8,8);
  if(App.session.supervisor())acciones.getChildren().addAll(boton("Crear combo",this::crear),boton("Editar combo",this::editar),boton("Desactivar combo",this::desactivar));
  acciones.getChildren().addAll(boton("Ver componentes",this::detalle),boton("Cobrar combo",this::vender),boton("Actualizar",this::cargar));
  for(String k:List.of("id","nombre","precio")){var col=new TableColumn<Map<String,Object>,String>(k);col.setCellValueFactory(v->new SimpleStringProperty(Objects.toString(v.getValue().get(k),"")));col.setPrefWidth(180);tabla.getColumns().add(col);}
  tabla.setPrefHeight(430);getChildren().addAll(new Label("Combos de servicios y productos"),acciones,mensaje,tabla);VBox.setVgrow(tabla,Priority.ALWAYS);cargar();
 }
 private Button boton(String nombre,Runnable r){Button b=new Button(nombre);b.setOnAction(e->{try{r.run();}catch(Exception ex){mensaje.setText(App.friendly(ex));}});return b;}
 private long seleccionado(){var r=tabla.getSelectionModel().getSelectedItem();if(r==null)throw new IllegalArgumentException("Seleccione un combo.");return Store.id(r,"id");}
 private void cargar(){var s=App.session;App.work(()->service.listar(s),v->tabla.getItems().setAll(v),mensaje);}
 private void desactivar(){long id=seleccionado();var s=App.session;App.work(()->{service.desactivar(s,id);return true;},v->{cargar();mensaje.setText("Combo desactivado.");},mensaje);}
 private void detalle(){long id=seleccionado();var s=App.session;App.work(()->service.detalle(s,id),v->{StringBuilder t=new StringBuilder();for(var x:v)t.append(x.get("tipo")).append(": ").append(x.get("nombre")).append(" × ").append(x.get("cantidad")).append("\n");Alert a=new Alert(Alert.AlertType.INFORMATION,t.toString(),ButtonType.OK);a.initOwner(App.window);a.setTitle("Componentes del combo");a.showAndWait();},mensaje);}
 private <T> Dialog<T> dialogo(String titulo){Dialog<T>d=new Dialog<>();d.initOwner(App.window);d.setTitle(titulo);d.getDialogPane().getStylesheets().add(getClass().getResource("/vistas/styles.css").toExternalForm());Tema.aplicar(d.getDialogPane());d.getDialogPane().getButtonTypes().addAll(ButtonType.OK,ButtonType.CANCEL);return d;}
 private void crear(){formulario(null);}
 private void editar(){var fila=tabla.getSelectionModel().getSelectedItem();if(fila==null)throw new IllegalArgumentException("Seleccione un combo.");formulario(new HashMap<>(fila));}
 private void formulario(Map<String,Object> actual){var s=App.session;long id=actual==null?0:Store.id(actual,"id");App.work(()->{
   var datos=new HashMap<String,Object>();datos.put("productos",new EnterpriseService().catalog(s,"productos"));datos.put("servicios",App.service.options(s,"servicios"));datos.put("componentes",id==0?List.of():service.detalle(s,id));return datos;
  },datos->{
  Dialog<Boolean>d=dialogo(id==0?"Crear combo":"Editar combo");TextField nombre=new TextField(actual==null?"":Store.text(actual,"nombre")),precio=new TextField(actual==null?"":Store.text(actual,"precio"));ComboBox<String> tipo=new ComboBox<>();tipo.getItems().addAll("Producto","Servicio");tipo.setValue("Servicio");ComboBox<Option> componente=new ComboBox<>();Spinner<Integer> cantidad=new Spinner<>(1,100,1);ListView<String> lista=new ListView<>();lista.setPrefHeight(120);List<CombosService.Item> ps=new ArrayList<>(),ss=new ArrayList<>();List<Boolean> tipos=new ArrayList<>();
  nombre.setId("comboNombre");precio.setId("comboPrecio");lista.setId("comboComponentes");
  Label error=new Label();error.setWrapText(true);error.getStyleClass().add("message");
  @SuppressWarnings("unchecked") List<Map<String,Object>> componentes=(List<Map<String,Object>>)datos.get("componentes");
  for(var c:componentes){boolean prod=Store.text(c,"tipo").equals("Producto");int cantidadActual=(int)Store.id(c,"cantidad");(prod?ps:ss).add(new CombosService.Item(Store.id(c,"id"),cantidadActual));tipos.add(prod);lista.getItems().add(Store.text(c,"tipo")+": "+Store.text(c,"nombre")+" × "+cantidadActual);}
  Runnable cambio=()->{ @SuppressWarnings("unchecked") List<Option> opciones=(List<Option>)datos.get(tipo.getValue().equals("Producto")?"productos":"servicios");componente.getItems().setAll(opciones);componente.getSelectionModel().clearSelection();};tipo.setOnAction(e->cambio.run());cambio.run();
  Button agregar=new Button("Agregar componente");agregar.setOnAction(e->{if(componente.getValue()==null){error.setText("Seleccione un componente.");return;}boolean prod=tipo.getValue().equals("Producto");(prod?ps:ss).add(new CombosService.Item(componente.getValue().id(),cantidad.getValue()));tipos.add(prod);lista.getItems().add(tipo.getValue()+": "+componente.getValue().nombre()+" × "+cantidad.getValue());});
  Button quitar=new Button("Quitar seleccionado");quitar.setOnAction(e->{int i=lista.getSelectionModel().getSelectedIndex();if(i<0)return;boolean prod=tipos.remove(i);int j=0;for(int k=0;k<i;k++)if(tipos.get(k)==prod)j++;(prod?ps:ss).remove(j);lista.getItems().remove(i);});
  VBox box=new VBox(8,new Label("Nombre"),nombre,new Label("Precio total"),precio,tipo,componente,cantidad,new FlowPane(8,8,agregar,quitar),lista);box.setPadding(new javafx.geometry.Insets(16));edu.unev.barberia.ui.Responsive.content(d,box,error,460,480);
  Button ok=(Button)d.getDialogPane().lookupButton(ButtonType.OK);error.textProperty().addListener((o,a1,b1)->{if(!b1.equals("Procesando…"))ok.setDisable(false);});
  ok.addEventFilter(javafx.event.ActionEvent.ACTION,e->{e.consume();try{String n=nombre.getText();BigDecimal p=new BigDecimal(precio.getText());if(ps.isEmpty()&&ss.isEmpty())throw new IllegalArgumentException("Agregue componentes.");var productos=List.copyOf(ps);var servicios=List.copyOf(ss);ok.setDisable(true);App.work(()->{if(id==0)service.crear(s,n,p,productos,servicios);else service.editar(s,id,n,p,productos,servicios);return true;},v->{d.close();cargar();mensaje.setText(id==0?"Combo creado.":"Combo actualizado.");},error);}catch(Exception ex){error.setText(App.friendly(ex));}});d.showAndWait();
 },mensaje);}
 private void vender(){long combo=seleccionado();var s=App.session;
  App.work(()->Map.of("clientes",App.service.options(s,"clientes"),"barberos",App.service.options(s,"empleados")),datos->{
   Dialog<Void>d=dialogo("Cobrar combo");ComboBox<Option> cliente=new ComboBox<>(),barbero=new ComboBox<>();cliente.getItems().setAll(datos.get("clientes"));barbero.getItems().setAll(datos.get("barberos"));ComboBox<String> metodo=new ComboBox<>();metodo.getItems().addAll("EFECTIVO","TARJETA","TRANSFERENCIA");metodo.setValue("EFECTIVO");TextField recibido=new TextField("0");Label error=new Label();error.setWrapText(true);error.getStyleClass().add("message");
   VBox box=new VBox(8,new Label("Cliente"),cliente,new Label("Barbero (necesario para servicios)"),barbero,new Label("Método de pago"),metodo,new Label("Efectivo recibido"),recibido);box.setPadding(new javafx.geometry.Insets(16));edu.unev.barberia.ui.Responsive.content(d,box,error,420,400);
   Button ok=(Button)d.getDialogPane().lookupButton(ButtonType.OK);error.textProperty().addListener((o,a,b)->{if(!b.equals("Procesando…"))ok.setDisable(false);});
   ok.addEventFilter(javafx.event.ActionEvent.ACTION,e->{e.consume();try{if(cliente.getValue()==null)throw new IllegalArgumentException("Seleccione un cliente.");long client=cliente.getValue().id(),empleado=barbero.getValue()==null?0L:barbero.getValue().id();String forma=metodo.getValue();BigDecimal pago=new BigDecimal(recibido.getText());ok.setDisable(true);App.work(()->service.vender(s,combo,client,empleado,forma,pago),id->{d.close();cargar();mensaje.setText("Combo cobrado. Venta #"+id+". Los servicios asignados aparecen en Atenciones.");},error);}catch(Exception ex){error.setText(App.friendly(ex));}});d.showAndWait();
  },mensaje);
 }
}
