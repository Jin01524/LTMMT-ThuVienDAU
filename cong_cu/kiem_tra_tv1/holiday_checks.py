"""Holiday settings through the production dispatcher and an isolated MySQL only."""
import json
from concurrent.futures import ThreadPoolExecutor


def verify_holiday_calendar(request, sql, check, tokens, accounts, bindir):
    manager, admin, librarian = (tokens[r] for r in ('QUAN_LY_THU_VIEN', 'QUAN_TRI', 'THU_THU'))

    def good(command, payload, token=manager):
        response = request(command, payload, token)
        assert response['success'], response
        return response['data']

    def current():
        return good('TV1_CONFIGURATION', {})

    def update(dates, confirmed=True, revision=None, token=manager):
        return request('TV1_HOLIDAY_SAVE', {'dates': dates, 'confirmed': confirmed,
                                          'revision': revision or current()['revision']}, token)

    def save(dates, confirmed=True, token=manager):
        response = update(dates, confirmed, token=token)
        assert response['success'], response
        return response['data']

    path = bindir / 'Cau_hinh_du_an.json'
    original = json.loads(current()['json'])
    before = path.read_bytes()
    for role in ('BIEN_MUC', 'THU_THU', 'DOC_GIA'):
        response = update(['2026-02-02'], token=tokens[role])
        check(not response['success'] and path.read_bytes() == before, 'holiday save denied without mutation: ' + role)
    check(not update([], token=None)['success'], 'holiday save requires authenticated frame token')
    for dates in (['2026-02-30'], ['02/02/2026'], ['2026-2-2'], ['2026-02-02', '2026-02-02'], [None], None, ['2026-01-01'] * 10001):
        check(not update(dates)['success'] and path.read_bytes() == before, 'holiday invalid dates rejected without mutation: ' + str(dates)[:65])
    check(not request('TV1_HOLIDAY_SAVE', None, manager)['success'], 'holiday save rejects missing payload')
    check(not request('TV1_HOLIDAY_SAVE', {'dates': [], 'confirmed': True, 'revision': ''}, manager)['success'], 'holiday save requires revision')

    actor = next(a['id'] for a in accounts if a['role'] == 'THU_THU')
    title = int(sql("USE ThuVienDAU;INSERT INTO DauTaiLieu(NhanDe,LoaiTaiLieu) VALUES('Holiday fixture','SACH');SELECT LAST_INSERT_ID();"))
    book = int(sql(f"USE ThuVienDAU;INSERT INTO BanTaiLieu(IdDauTaiLieu,MaVach,SoDangKyCaBiet,GiaBia) VALUES({title},'HOLIDAY-BC','HOLIDAY-DK',80000);SELECT LAST_INSERT_ID();"))

    def loan(reader):
        ticket = int(sql(f"USE ThuVienDAU;INSERT INTO PhieuMuon(IdDocGia,IdThuThu,ThoiDiemMuon,TrangThai) VALUES({reader},{actor},'2026-01-20','DA_DONG');SELECT LAST_INSERT_ID();"))
        return int(sql(f"USE ThuVienDAU;INSERT INTO ChiTietPhieuMuon(IdPhieuMuon,IdDocGia,IdBanTaiLieu,IdDauTaiLieu,HanTra,ThoiDiemTra,IdNguoiNhanTra,TrangThai) VALUES({ticket},{reader},{book},{title},'2026-01-30 23:59:59','2026-02-04 09:00:00',{actor},'DA_TRA');SELECT LAST_INSERT_ID();"))

    detail, staff_detail = loan(1), loan(2)

    def candidate(ident):
        rows = good('TV3_VIOLATION_CANDIDATES', {'keyword': 'TEST-'}, librarian)
        return next(row for row in rows if row['detailId'] == ident and row['violationType'] == 'QUA_HAN')

    def create(ident):
        return request('TV3_VIOLATION_CREATE', {'detailId': ident, 'violationType': 'QUA_HAN', 'description': 'Synthetic holiday calculation test'}, librarian)

    saved = save(['2026-02-03', '2026-02-02'], False)
    check(json.loads(saved['json'])['NgayLeTetMienPhat'] == ['2026-02-02', '2026-02-03'], 'manager saves sorted dates through TCP')
    check(not candidate(detail)['isCalendarFinalized'] and not create(detail)['success'], 'unconfirmed calendar blocks student final fine')
    check(create(staff_detail)['data']['amount'] == 0, 'staff overdue notice does not become a monetary fine')
    saved = save(['2026-02-03', '2026-02-02'])
    item = candidate(detail)
    check((item['rawOverdueDays'], item['holidayDaysExcluded'], item['chargeableDays'], item['suggestedAmount']) == (5, 2, 3, 6000), 'saved calendar immediately excludes two days: 5 minus 2 times 2000 = 6000')
    check(json.loads(path.read_text('utf8'))['DaXacNhanLichMienPhat'] is True, 'confirmed calendar persists in server configuration file')
    changed = json.loads(saved['json'])
    check({k: v for k, v in changed.items() if k not in ('NgayLeTetMienPhat', 'DaXacNhanLichMienPhat')} ==
          {k: v for k, v in original.items() if k not in ('NgayLeTetMienPhat', 'DaXacNhanLichMienPhat')}, 'holiday save preserves all other configuration sections')
    check(int(sql("USE ThuVienDAU;SELECT COUNT(*) FROM NhatKy WHERE HanhDong='CAU_HINH_NGAY_LE_TET'")) >= 2, 'holiday changes write before/after audit entries')

    stale_revision = saved['revision']
    save([], token=admin)
    item = candidate(detail)
    check(item['chargeableDays'] == 5 and item['suggestedAmount'] == 10000, 'confirmed empty calendar does not automatically exclude weekends')
    check(not update(['2026-02-02'], revision=stale_revision)['success'], 'stale second client cannot overwrite calendar')

    revision = current()['revision']
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(lambda dates: update(dates, revision=revision), [['2026-02-02'], ['2026-02-03']]))
    check(sum(r['success'] for r in results) == 1, 'concurrent calendar edits accept one revision and reject stale writer')

    save(['2026-02-02', '2026-02-03', '2024-02-29', '2027-02-02'])
    check(candidate(detail)['suggestedAmount'] == 6000, 'leap dates and other years do not alter unrelated overdue interval')
    created = create(detail)
    check(created['success'] and created['data']['amount'] == 6000, 'server finalizes fine using saved holidays')
    identity = created['data']['violationId']
    save([])
    check(sql(f'USE ThuVienDAU;SELECT SoTien FROM ViPham WHERE IdViPham={identity}') == '6000', 'later calendar changes do not rewrite existing fines')

    before = path.read_bytes()
    sql("REVOKE INSERT ON ThuVienDAU.* FROM 'fixture'@'127.0.0.1';")
    try:
        check(not update(['2026-02-02'])['success'] and path.read_bytes() == before, 'failed audit/database write leaves calendar unchanged')
    finally:
        sql("GRANT INSERT ON ThuVienDAU.* TO 'fixture'@'127.0.0.1';")

    save(original['NgayLeTetMienPhat'], original['DaXacNhanLichMienPhat'])
    check(json.loads(path.read_text('utf8')) == original, 'test restores original isolated calendar')

    def hours_payload(sun_open=False, mon_open='07:30', mon_close='11:30', rev=None):
        days = []
        for k in ('ThuHai', 'ThuBa', 'ThuTu', 'ThuNam', 'ThuSau'):
            days.append({'dayKey': k, 'isOpen': True, 'morningOpen': mon_open, 'morningClose': mon_close, 'hasAfternoon': True, 'afternoonOpen': '13:30', 'afternoonClose': '17:00'})
        days.append({'dayKey': 'ThuBay', 'isOpen': True, 'morningOpen': '07:30', 'morningClose': '11:30', 'hasAfternoon': False, 'afternoonOpen': '13:30', 'afternoonClose': '17:00'})
        days.append({'dayKey': 'ChuNhat', 'isOpen': sun_open, 'morningOpen': '08:00', 'morningClose': '11:00', 'hasAfternoon': False, 'afternoonOpen': '13:30', 'afternoonClose': '17:00'})
        return {'days': days, 'stopBorrowMinutesBeforeClose': 15, 'revision': rev or current()['revision']}

    hours_before = path.read_bytes()
    for role in ('BIEN_MUC', 'THU_THU', 'DOC_GIA'):
        check(not request('TV1_OPENING_HOURS_SAVE', hours_payload(), tokens[role])['success'] and path.read_bytes() == hours_before,
              'opening hours save denied without mutation: ' + role)
    check(not request('TV1_OPENING_HOURS_SAVE', hours_payload(mon_open='12:00', mon_close='11:30'), manager)['success'],
          'opening hours rejects open >= close')
    saved_hours = good('TV1_OPENING_HOURS_SAVE', hours_payload(sun_open=True, mon_open='08:00', mon_close='11:30'), manager)
    saved_hours_json = json.loads(saved_hours['json'])
    check(saved_hours_json['ThoiGianMoCua']['ChuNhat'] == [['08:00', '11:00']] and saved_hours_json['ThoiGianMoCua']['ThuHai'][0][0] == '08:00',
          'manager saves 7-day opening hours over TCP')
    good('TV1_OPENING_HOURS_SAVE', hours_payload(sun_open=False, mon_open='07:30', mon_close='11:30', rev=saved_hours['revision']), manager)
    check(int(sql("USE ThuVienDAU;SELECT COUNT(*) FROM NhatKy WHERE HanhDong='CAU_HINH_GIO_MO_CUA'")) >= 2,
          'opening hours writes audit entries')

    def rules_payload(rev=None, **overrides):
        base = {
            'studentMaxBooks': 2,
            'studentLoanDays': 10,
            'studentDailyFine': 2000,
            'staffMaxBooks': 3,
            'staffLoanDays': 15,
            'staffDailyFine': 0,
            'studyDefaultMonths': 4,
            'studyMaxMonths': 5,
            'renewMaxNormalDays': 10,
            'renewMaxStudyMonths': 5,
            'requireNoOtherRequest': True,
            'minSuspensionDays': 7,
            'maxSuspensionDays': 28,
            'lostBookPriceMultiplier': 2,
            'replacementTechFee': 20000,
            'revision': rev or current()['revision']
        }
        base.update(overrides)
        return base

    rules_before = path.read_bytes()
    for role in ('BIEN_MUC', 'THU_THU', 'DOC_GIA'):
        check(not request('TV1_BORROW_RULES_SAVE', rules_payload(), tokens[role])['success'] and path.read_bytes() == rules_before,
              'borrow rules save denied without mutation: ' + role)
    check(not request('TV1_BORROW_RULES_SAVE', rules_payload(minSuspensionDays=30, maxSuspensionDays=10), manager)['success'],
          'borrow rules rejects minSuspensionDays > maxSuspensionDays')
    check(not request('TV1_BORROW_RULES_SAVE', rules_payload(studyDefaultMonths=6, studyMaxMonths=4), manager)['success'],
          'borrow rules rejects studyDefaultMonths > studyMaxMonths')
    check(not request('TV1_BORROW_RULES_SAVE', rules_payload(renewMaxNormalDays=0), manager)['success'],
          'borrow rules rejects renewMaxNormalDays <= 0')

    saved_rules = good('TV1_BORROW_RULES_SAVE', rules_payload(
        studentMaxBooks=4,
        renewMaxNormalDays=12,
        renewMaxStudyMonths=6,
        minSuspensionDays=5,
        maxSuspensionDays=45,
        lostBookPriceMultiplier=3,
        replacementTechFee=25000), manager)
    saved_rules_json = json.loads(saved_rules['json'])
    check(saved_rules_json['Muon']['SinhVien']['SoDauSachToiDa'] == 4
          and saved_rules_json['GiaHan']['ToiDaNgayMuonThuong'] == 12
          and saved_rules_json['GiaHan']['ToiDaThangMuonHoc'] == 6
          and saved_rules_json['DinhChiSinhVien']['SoNgayToiDa'] == 45
          and saved_rules_json['BoiThuong']['PhiKyThuatDenSach'] == 25000,
          'manager saves borrow rules over TCP')
    good('TV1_BORROW_RULES_SAVE', rules_payload(rev=saved_rules['revision']), manager)
    check(int(sql("USE ThuVienDAU;SELECT COUNT(*) FROM NhatKy WHERE HanhDong='CAU_HINH_QUY_TAC_MUON'")) >= 2,
          'borrow rules writes audit entries')
