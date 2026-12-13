namespace ThuVienDAU.Catalog;
public sealed partial class StocktakeForm
{
    internal StorageLocationItem? UiLocation => location;
    public StorageLocationItem? UiActualLocation => actualLocation;
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"inventory",new Dictionary<string,Control>{{"rounds",rounds},{"name",name},{"barcode",barcode},{"actualLocation",actualLocationBox},{"damaged",damaged},{"details",details},{"Status",Status}});
}
