namespace ThuVienDAU.Circulation.LT01;
public sealed partial class ReserveForm
{
    internal event Action? UiStateChanged;
    internal event Action<int>? SelectTabRequested;
    internal bool UiReaderEligible => _readerEligible;
    internal bool UiIsStudyPurpose => IsStudyPurpose;
    private void RequestTab(int index) => SelectTabRequested?.Invoke(index);
    protected override void ConfigureWorkspace() => NativeLayouts.Configure(this, "reserve", new Dictionary<string, Control>
    {
        { "_txtMatchCode", _txtMatchCode },
        { "_btnMatchCode", _btnMatchCode },
        { "_lblMatchInfo", _lblMatchInfo },
        { "_btnConfirmLoan", _btnConfirmLoan },
        { "_txtReaderCode", _txtReaderCode },
        { "_btnFindReader", _btnFindReader },
        { "_lblReaderInfo", _lblReaderInfo },
        { "_cboPurpose", _cboPurpose },
        { "_cboSemesterMonths", _cboSemesterMonths },
        { "_txtPurposeNote", _txtPurposeNote },
        { "_txtTitleQuery", _txtTitleQuery },
        { "_btnFindTitles", _btnFindTitles },
        { "_gridTitles", _gridTitles },
        { "_btnCreateReserve", _btnCreateReserve },
        { "_txtListFilter", _txtListFilter },
        { "_btnRefreshList", _btnRefreshList },
        { "_gridReservations", _gridReservations },
        { "_btnUseForMatch", _btnUseForMatch },
        { "_btnReprintSlip", _btnReprintSlip },
        { "_btnCancelReserve", _btnCancelReserve }
    });
}
