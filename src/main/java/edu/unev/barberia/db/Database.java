package edu.unev.barberia.db;

import com.zaxxer.hikari.*;
import java.io.*;
import java.nio.file.*;
import java.sql.*;
import java.util.*;

/** Pool utilitario, configuración externa y credenciales fuera del código. */
public final class Database {
  private static HikariDataSource pool;
  private static Properties config;

  static {
    System.setProperty("com.mysql.cj.disableAbandonedConnectionCleanup", "true");
  }

  private Database() {}

  public static synchronized Properties config() {
    if (config == null) {
      config = new Properties();
      try (var in =
          Files.newInputStream(
              Path.of(System.getProperty("barberia.config", "config.properties")))) {
        config.load(in);
      } catch (IOException e) {
        throw new IllegalStateException(
            "Falta config.properties. Copie la plantilla y configure la conexión.");
      }
    }
    return config;
  }

  public static String option(String key, String def) {
    return System.getenv()
        .getOrDefault(key.toUpperCase().replace('.', '_'), config().getProperty(key, def));
  }

  public static synchronized Connection connection() throws SQLException {
    if (pool == null) {
      String url = option("db.url", "");
      if (!url.startsWith("jdbc:mariadb:") && !url.startsWith("jdbc:mysql:"))
        throw new SQLException("URL JDBC no admitida.");
      HikariConfig c = new HikariConfig();
      configurarTls(c, url);
      c.setJdbcUrl(url);
      c.setUsername(option("db.user", ""));
      c.setPassword(option("db.password", ""));
      c.setMaximumPoolSize(4);
      c.setConnectionTimeout(10000);
      c.setValidationTimeout(3000);
      c.setPoolName("BarberiaV3");
      pool = new HikariDataSource(c);
    }
    return pool.getConnection();
  }

  /** VERIFY_CA requiere aceptación explícita y un almacén exclusivo de la CA verificada. */
  static void configurarTls(HikariConfig c, String url) throws SQLException {
    boolean mysql = url.startsWith("jdbc:mysql:");
    java.net.URI uri;
    try { uri = java.net.URI.create(url.substring(5)); }
    catch (IllegalArgumentException ex) { throw new SQLException("URL JDBC inválida.", ex); }
    String host = uri.getHost();
    if (host == null) throw new SQLException("La URL debe indicar un servidor único.");
    boolean local = host.equalsIgnoreCase("localhost") || host.equals("127.0.0.1") || host.equals("::1");
    Map<String,String> params = new HashMap<>();
    if (uri.getRawQuery() != null) for (String pair : uri.getRawQuery().split("&")) {
      String[] kv = pair.split("=", 2);
      String key = java.net.URLDecoder.decode(kv[0], java.nio.charset.StandardCharsets.UTF_8).toLowerCase(Locale.ROOT);
      String value = kv.length == 2 ? java.net.URLDecoder.decode(kv[1], java.nio.charset.StandardCharsets.UTF_8) : "";
      if (params.putIfAbsent(key, value) != null) throw new SQLException("Parámetro JDBC duplicado: " + key);
    }
    for (String key : List.of("usessl", "requiressl", "verifyservercertificate", "trustcertificatekeystoreurl", "trustcertificatekeystorepassword", "trustcertificatekeystoretype", "fallbacktosystemtruststore"))
      if (params.containsKey(key)) throw new SQLException("Configure las opciones TLS mediante las propiedades del sistema, no en la URL.");
    String mode = params.getOrDefault("sslmode", "");
    if (mysql && mode.equalsIgnoreCase("VERIFY_CA")) {
      if (!Boolean.parseBoolean(option("db.tls.allowVerifyCa", "false")))
        throw new SQLException("VERIFY_CA requiere db.tls.allowVerifyCa=true; no verifica el nombre del servidor.");
      String path = option("db.tls.trustStore", "");
      String password = option("db.tls.trustStorePassword", "");
      if (path.isBlank() || password.isBlank() || !Files.isRegularFile(Path.of(path)))
        throw new SQLException("VERIFY_CA requiere un almacén de CA existente y su contraseña.");
      c.addDataSourceProperty("trustCertificateKeyStoreUrl", Path.of(path).toAbsolutePath().toUri().toString());
      c.addDataSourceProperty("trustCertificateKeyStoreType", "PKCS12");
      c.addDataSourceProperty("trustCertificateKeyStorePassword", password);
      c.addDataSourceProperty("fallbackToSystemTrustStore", "false");
    } else if (!local && !(mysql && mode.equalsIgnoreCase("VERIFY_IDENTITY"))
        && !(!mysql && mode.equalsIgnoreCase("verify-full"))) {
      throw new SQLException("La base remota requiere TLS con verificación del certificado y del servidor.");
    }
  }

  public static synchronized void close() {
    if (pool != null) {
      pool.close();
      pool = null;
    }
  }

  public static synchronized void reload() {
    close();
    config = null;
  }
}
