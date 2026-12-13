namespace ThuVienDAU.Circulation.LT01;
public partial class BorrowForm
{
    internal BorrowReaderLookup? UiReader => _currentReader;
    internal bool UiCanBorrow => _readerEligible;
    internal int UiCartCount => _cart.Count;
    internal event Action? UiStateChanged;
    internal bool UiIsStudyBorrow => IsStudyBorrow;
    internal int? UiSemesterMonths => SelectedSemesterMonths;
    internal string UiDurationLabel(BorrowReaderLookup r) => IsStudyBorrow ? $"1 học kỳ ({SelectedSemesterMonths ?? 4} tháng)" : $"{r.LoanDays} ngày";
    internal DateTime UiExpectedDueDate(BorrowReaderLookup r) => IsStudyBorrow ? DateTime.Today.AddMonths(SelectedSemesterMonths ?? 4) : DateTime.Today.AddDays(r.LoanDays);
    internal void UiRemoveCopy(int index){if(index<0||index>=_cart.Count)return;_cart.RemoveAt(index);RefreshGrid();}
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this,"borrow",new Dictionary<string,Control>{{"_txtReaderCode",_txtReaderCode},{"_btnFindReader",_btnFindReader},{"_lblReaderInfo",_lblReaderInfo},{"_txtBarcode",_txtBarcode},{"_btnAddCopy",_btnAddCopy},{"_btnRemoveCopy",_btnRemoveCopy},{"_cboPurpose",_cboPurpose},{"_cboSemesterMonths",_cboSemesterMonths},{"_txtPurposeNote",_txtPurposeNote},{"_grid",_grid},{"_btnSubmit",_btnSubmit},{"_btnReset",_btnReset}});
}
