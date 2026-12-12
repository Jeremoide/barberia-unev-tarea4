namespace FadeFlow.Personal;

public static partial class StaffPages
{
    public static string ComboCatalog(ComboCatalogData data, string token, string? basePath = null,
        long editId = 0, string? notice = null, string? error = null)
    {
        var selected = data.Combos.FirstOrDefault(x => x.Id == editId && x.Active);
        string Parts(IReadOnlyList<CatalogItem> items, IReadOnlyDictionary<long, int> quantities, string prefix) =>
            string.Join("", items.Select(item => $"<label class=\"card\">{E(item.Name)} · {item.Price:C}<input aria-label=\"Cantidad {E(item.Name)}\" name=\"{prefix}_{item.Id}\" type=\"number\" min=\"0\" max=\"100\" value=\"{(quantities.TryGetValue(item.Id, out var n) ? n : 0)}\"></label>"));
        var comboRows = string.Join("", data.Combos.Select(combo => $"<tr><td>{E(combo.Name)}</td><td>{combo.Price:C}</td><td>{(combo.Active ? "Activo" : "Inactivo")}</td><td>{(combo.Active ? $"<a href=\"combos/catalogo?id={combo.Id}\">Editar</a> <form class=\"inline-form\" method=\"post\" action=\"combos/catalogo/{combo.Id}/desactivar\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><button type=\"submit\">Desactivar</button></form>" : "—")}</td></tr>"));
        var name = selected?.Name ?? ""; var price = selected is null ? "" : selected.Price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        var title = selected is null ? "Crear combo" : "Editar combo";
        var body = $"<nav><a href=\"combos\">← Venta de combos</a> · <a href=\"\">Panel</a></nav><section class=\"panel\"><h1>Catálogo de combos</h1>{Error(error)}{(notice is null ? "" : $"<p class=\"notice\">{E(notice)}</p>")}<p class=\"muted\">Combina servicios, productos o ambos. Las ventas existentes conservan su detalle histórico.</p><h2>{E(title)}</h2><form method=\"post\" action=\"combos/catalogo/guardar\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><input type=\"hidden\" name=\"id\" value=\"{(selected?.Id ?? 0)}\"><label>Nombre<input name=\"nombre\" maxlength=\"120\" value=\"{E(name)}\" required></label><label>Precio final (RD$)<input name=\"precio\" type=\"number\" min=\"0.01\" max=\"10000000\" step=\"0.01\" value=\"{price}\" required></label><h2>Servicios (cantidad 0 a 100)</h2><div class=\"grid\">{Parts(data.Services, selected?.Services ?? new Dictionary<long,int>(), "servicio")}</div><h2>Productos (cantidad 0 a 100)</h2><div class=\"grid\">{Parts(data.Products, selected?.Products ?? new Dictionary<long,int>(), "producto")}</div><div class=\"actions\"><button>Guardar combo</button>{(selected is null ? "" : "<a href=\"combos/catalogo\">Cancelar edición</a>")}</div></form></section><section class=\"panel\"><h2>Combos configurados</h2><div class=\"table-wrap\"><table><thead><tr><th>Combo</th><th>Precio</th><th>Estado</th><th>Acciones</th></tr></thead><tbody>{(comboRows.Length == 0 ? "<tr><td colspan=\"4\">Todavía no hay combos.</td></tr>" : comboRows)}</tbody></table></div></section>";
        return Layout("Catálogo de combos", body, basePath);
    }
}
