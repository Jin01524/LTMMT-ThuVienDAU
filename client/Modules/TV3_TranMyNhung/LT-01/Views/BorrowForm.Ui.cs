namespace ThuVienDAU.Circulation.LT01;
public partial class BorrowForm
{
    internal BorrowReaderLookup? UiReader => _currentReader;
    internal int UiCartCount => _cart.Count;
    internal void UiRemoveCopy(int index){if(index<0||index>=_cart.Count)return;_cart.RemoveAt(index);RefreshGrid();}
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"borrow",new Dictionary<string,Control>{{"_txtReaderCode",_txtReaderCode},{"_btnFindReader",_btnFindReader},{"_lblReaderInfo",_lblReaderInfo},{"_txtBarcode",_txtBarcode},{"_btnAddCopy",_btnAddCopy},{"_btnRemoveCopy",_btnRemoveCopy},{"_grid",_grid},{"_btnSubmit",_btnSubmit},{"_btnReset",_btnReset}});
}
