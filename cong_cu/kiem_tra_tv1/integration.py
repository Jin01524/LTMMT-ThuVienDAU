"""Real TCP server + isolated MySQL; no production database/config mutations."""
from pathlib import Path
from datetime import datetime,timedelta,timezone
import subprocess,socket,json,struct,time,shutil,os,sys,secrets,hashlib
from concurrent.futures import ThreadPoolExecutor
from holiday_checks import verify_holiday_calendar
r=Path(__file__).resolve().parents[2];work=r/'.tooling'/('tv1-merge-fixture-'+str(time.time_ns()));work.mkdir(parents=True);data=work/'mysql-data';data.mkdir();bindir=work/'server-fixture';shutil.copytree(r/'server/bin/Release/net10.0',bindir,ignore=shutil.ignore_patterns('appsettings.local.json'))
mysqlbin=Path(sys.argv[1]) if len(sys.argv)>1 else Path('C:/Program Files/MySQL/MySQL Server 8.0/bin');flags=subprocess.CREATE_NO_WINDOW
logs=[];dbproc=None;server=None;accounts=[]
def port():
 with socket.socket() as s:s.bind(('127.0.0.1',0));return s.getsockname()[1]
def run(args,**kw):return subprocess.run(list(map(str,args)),capture_output=True,creationflags=flags,**kw)
pdb=port();pserver=port();args=[mysqlbin/'mysql.exe','--no-defaults','--protocol=TCP','-h127.0.0.1',f'-P{pdb}','-uroot','--default-character-set=utf8mb4','--batch','--skip-column-names']
def sql(text):
 v=run(args,input=text.encode('utf8'));assert v.returncode==0,v.stderr.decode('utf8',errors='replace');return v.stdout.decode('utf8').strip()
def check(ok,label):
 assert ok,label;logs.append('PASS '+label);print(logs[-1],flush=True)
def request(cmd,payload=None,token=None):
 req={'version':1,'requestId':str(time.time_ns()),'command':cmd,'payload':payload,'sessionToken':token};body=json.dumps(req).encode()
 with socket.create_connection(('127.0.0.1',pserver),timeout=15) as s:
  s.sendall(struct.pack('>i',len(body))+body)
  def exact(n):
   out=b''
   while len(out)<n:
    b=s.recv(n-len(out));assert b,'truncated TCP response';out+=b
   return out
  return json.loads(exact(struct.unpack('>i',exact(4))[0]))
def login(role):
 a=next(x for x in accounts if x['role']==role);v=request('AUTH_LOGIN',{'username':a['username'],'password':a['password']});assert v['success'],v;return v['data']['sessionId']
try:
 v=run([mysqlbin/'mysqld.exe','--no-defaults','--initialize-insecure',f'--datadir={data}']);assert v.returncode==0,v.stderr
 dbproc=subprocess.Popen([str(mysqlbin/'mysqld.exe'),'--no-defaults',f'--datadir={data}',f'--port={pdb}','--bind-address=127.0.0.1','--mysqlx=OFF',f'--log-error={work}/mysql.log'],creationflags=flags)
 for _ in range(120):
  if run(args+['-e','SELECT 1']).returncode==0:break
  time.sleep(.25)
 else:raise RuntimeError('MySQL startup timeout')
 sql((r/'csdl/01_Tao_CSDL.sql').read_text('utf8'))
 sql("USE ThuVienDAU;INSERT INTO DocGia(MaDinhDanhTruong,HoTen,LoaiDocGia) VALUES('TEST-STUDENT','Student fixture','SINH_VIEN'),('TEST-TEACHER','Teacher fixture','GIANG_VIEN');")
 for role in ['QUAN_TRI','QUAN_LY_THU_VIEN','BIEN_MUC','THU_THU','DOC_GIA']:
  password=secrets.token_urlsafe(18);salt=secrets.token_bytes(16);hashvalue=b'\x01'+salt+hashlib.pbkdf2_hmac('sha256',password.encode(),salt,100000,32)
  identity=int(sql(f"USE ThuVienDAU;INSERT INTO TaiKhoan(TenDangNhap,MatKhauDaBam,VaiTro,DangHoatDong,IdDocGia) VALUES('{role}',X'{hashvalue.hex()}','{role}',1,{'1' if role=='DOC_GIA' else 'NULL'});SELECT LAST_INSERT_ID();"))
  accounts.append({'username':role,'role':role,'password':password,'id':identity})
 password=secrets.token_urlsafe(24);sql(f"CREATE USER 'fixture'@'127.0.0.1' IDENTIFIED BY '{password}';GRANT ALL PRIVILEGES ON ThuVienDAU.* TO 'fixture'@'127.0.0.1';")
 (bindir/'appsettings.local.json').write_text(json.dumps({'MySql':{'Server':'127.0.0.1','Port':pdb,'Database':'ThuVienDAU','User':'fixture','Password':password,'SslMode':'Preferred'}}),'utf8')
 server=subprocess.Popen(['dotnet',str(bindir/'ThuVienDAU.Server.dll'),'--port',str(pserver)],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=flags)
 for _ in range(80):
  try:request('PING');break
  except OSError:time.sleep(.1)
 else:raise RuntimeError('TCP server startup timeout')
 tokens={role:login(role) for role in ['QUAN_TRI','QUAN_LY_THU_VIEN','BIEN_MUC','THU_THU','DOC_GIA']};check(len(tokens)==5,'all five login roles work over TCP')
 admin=tokens['QUAN_TRI'];manager=tokens['QUAN_LY_THU_VIEN'];bm=tokens['BIEN_MUC'];reader=tokens['DOC_GIA'];librarian=tokens['THU_THU']
 ranges={'from':'2026-01-01T00:00:00','to':'2026-12-31T00:00:00'}
 def good(cmd,payload,token,label):
  v=request(cmd,payload,token);check(v['success'],label);return v['data']
 def bad(cmd,payload,token,label):check(not request(cmd,payload,token)['success'],label)
 good('TV1_READER_SEARCH',{'query':'TEST-STUDENT'},bm,'reader search retained after merge')
 bad('TV1_READER_SEARCH',{'query':'TEST'},None,'reader search needs authenticated frame token')
 bad('TV1_READER_SEARCH',{'query':'TEST'},reader,'reader cannot browse staff directory')
 bad('TV1_READER_SEARCH',{'query':'x'},bm,'short reader query rejected')
 check(good('TV1_READER_SEARCH',{'query':"' OR 1=1 --"},bm,'reader search parameterized')['readers']==[],'injection term does not return all readers')
 good('TV1_CONFIGURATION',{},admin,'system configuration JSON copied beside console server')
 bad('TV1_CONFIGURATION',{},reader,'reader cannot read system configuration')
 good('TV1_AUDIT',ranges,admin,'audit API retained over TCP')
 bad('TV1_AUDIT',ranges,bm,'cataloger cannot browse system audit')
 bad('TV1_AUDIT',{'from':ranges['to'],'to':ranges['from']},admin,'invalid audit date interval rejected')
 report=good('TV1_READER_REPORT',ranges,manager,'reader report retained over TCP');check(report['totalReaders']==2 and sum(x['count'] for x in report['byType'])==2,'report totals match fixture rows')
 check(good('TV1_READER_REPORT',ranges|{'readerType':'SINH_VIEN'},manager,'reader report filter works')['totalReaders']==1,'report student filter count')
 bad('TV1_READER_REPORT',ranges,librarian,'librarian cannot access reader report')
 permission={'readerId':1,'canBorrow':False,'reason':'Fixture borrow lock'}
 for t,label in [(bm,'cataloger'),(admin,'admin'),(manager,'manager')]:bad('TV1_BORROW_PERMISSION',permission,t,label+' cannot lock borrowing')
 good('TV1_BORROW_PERMISSION',permission,librarian,'librarian locks borrowing')
 check(sql('USE ThuVienDAU;SELECT DangHoatDong FROM TaiKhoan WHERE IdDocGia=1')=='1','borrow lock leaves reader login active')
 bad('TV1_BORROW_PERMISSION',permission|{'suspensionDays':99},librarian,'out-of-range suspensionDays rejected')
 timed=good('TV1_BORROW_PERMISSION',permission|{'suspensionDays':14},librarian,'librarian locks borrowing with direct suspensionDays')
 check(timed['borrowBlockedUntil'] is not None and sql('USE ThuVienDAU;SELECT KhoaDen IS NOT NULL FROM DocGia WHERE IdDocGia=1')=='1','suspensionDays persists KhoaDen')
 sql('USE ThuVienDAU;UPDATE DocGia SET KhoaDen=NULL WHERE IdDocGia=1;')
 good('TV1_BORROW_PERMISSION',permission|{'canBorrow':True},librarian,'librarian unlocks borrowing')
 good('TV1_BORROW_PERMISSION',permission|{'suspensionDays':14},librarian,'lock reader for auto-unlock expiry check')
 sql("USE ThuVienDAU;UPDATE DocGia SET KhoaDen='2020-01-01 00:00:00' WHERE IdDocGia=1;")
 reloaded_after_expiry=good('TV1_READER_SEARCH',{'query':'TEST-STUDENT'},librarian,'search triggers auto-unlock for expired suspension')['readers'][0]
 check(reloaded_after_expiry['canBorrow'] and reloaded_after_expiry['borrowBlockedUntil'] is None,'expired KhoaDen automatically unlocks reader borrow permission')
 bad('AUTH_PROVISION',{'username':'revoked_reader_acc','password':'Password123!','role':'DOC_GIA','readerId':1},admin,'admin can no longer provision DOC_GIA accounts')
 bad('TV1_BORROW_PERMISSION',permission|{'sessionId':librarian},bm,'payload cannot impersonate librarian frame token')
 target=next(a['id'] for a in accounts if a['role']=='DOC_GIA')
 good('AUTH_READER_STATUS',{'accountId':target,'isActive':False,'reason':'Fixture login lock'},admin,'admin locks reader login')
 a=next(a for a in accounts if a['role']=='DOC_GIA');bad('AUTH_LOGIN',{'username':a['username'],'password':a['password']},None,'locked reader cannot log in')
 check(sql('USE ThuVienDAU;SELECT DuocMuon FROM DocGia WHERE IdDocGia=1')=='1','login lock does not change borrowing')
 good('AUTH_READER_STATUS',{'accountId':target,'isActive':True,'reason':'Fixture login unlock'},admin,'admin unlocks reader login')
 bad('AUTH_READER_STATUS',{'accountId':target,'isActive':False,'reason':'Forbidden'},bm,'cataloger cannot lock reader login')
 bad('AUTH_READER_STATUS',{'accountId':target,'isActive':False,'reason':'Forbidden'},manager,'manager cannot lock reader login')
 good('TV2_DDC_LIST',{},bm,'real login session opens merged TV2 DDC')
 bad('TV2_DDC_LIST',{},reader,'reader cannot open TV2 catalog')
 bm_id=next(a['id'] for a in accounts if a['role']=='BIEN_MUC')
 sql(f'USE ThuVienDAU;UPDATE TaiKhoan SET DangHoatDong=0 WHERE IdTaiKhoan={bm_id}')
 bad('TV1_READER_SEARCH',{'query':'TEST'},bm,'disabled existing session denied by current DB account state')
 sql(f'USE ThuVienDAU;UPDATE TaiKhoan SET DangHoatDong=1 WHERE IdTaiKhoan={bm_id}');bm=login('BIEN_MUC')
 manager_id=next(a['id'] for a in accounts if a['role']=='QUAN_LY_THU_VIEN')
 sql(f"USE ThuVienDAU;UPDATE TaiKhoan SET VaiTro='THU_THU' WHERE IdTaiKhoan={manager_id}")
 bad('TV1_READER_REPORT',ranges,manager,'existing session rechecks changed DB role')
 sql(f"USE ThuVienDAU;UPDATE TaiKhoan SET VaiTro='QUAN_LY_THU_VIEN' WHERE IdTaiKhoan={manager_id}")
 good('AUTH_LOGOUT',{},bm,'logout command works')
 bad('TV1_READER_SEARCH',{'query':'TEST'},bm,'logged out session cannot use TV1')
 bad('TV2_DDC_LIST',{},bm,'logged out session cannot use TV2')
 reader=login('DOC_GIA')
 reader_acc=next(a for a in accounts if a['role']=='DOC_GIA')
 bad('AUTH_CHANGE_PASSWORD',{'currentPassword':'wrong-password','newPassword':'NewPassword123'},reader,'change password rejects wrong current password')
 bad('AUTH_CHANGE_PASSWORD',{'currentPassword':reader_acc['password'],'newPassword':'short'},reader,'change password rejects short new password')
 bad('AUTH_CHANGE_PASSWORD',{'currentPassword':reader_acc['password'],'newPassword':reader_acc['password']},reader,'change password rejects identical new password')
 good('AUTH_CHANGE_PASSWORD',{'currentPassword':reader_acc['password'],'newPassword':'NewPassword123!'},reader,'reader self-service password change succeeds')
 bad('AUTH_LOGIN',{'username':reader_acc['username'],'password':reader_acc['password']},None,'old password no longer logs in after change')
 reader=good('AUTH_LOGIN',{'username':reader_acc['username'],'password':'NewPassword123!'},None,'new password logs in after self-service change')['sessionId']
 reader_acc['password']='NewPassword123!'
 check(sql("USE ThuVienDAU;SELECT COUNT(*) FROM NhatKy WHERE HanhDong='DOI_MAT_KHAU'")=='1','password change writes DOI_MAT_KHAU audit entry')
 check(sql("USE ThuVienDAU;SELECT COUNT(*) FROM NhatKy WHERE HanhDong='DOI_MAT_KHAU' AND CAST(ChiTiet AS CHAR) LIKE '%NewPassword123!%'")=='0','password change audit omits plaintext password')
 sql(f"USE ThuVienDAU;INSERT INTO NhatKy(IdTaiKhoan,HanhDong,BangDuLieu,KhoaBanGhi,ChiTiet) SELECT {next(a['id'] for a in accounts if a['role']=='QUAN_TRI')},'TEST_LARGE','Test','0',JSON_OBJECT('value',REPEAT('x',3000)) FROM MucPhanLoaiDDC a CROSS JOIN MucPhanLoaiDDC b LIMIT 400;")
 oversized=request('TV1_AUDIT',ranges,admin);check(not oversized['success'] and '1 MiB' in oversized['error'],'oversized audit returns bounded actionable TCP error')
 sql("USE ThuVienDAU;DELETE FROM NhatKy WHERE HanhDong='TEST_LARGE'")
 fixture=work/'client-fixture.json';fixture.write_text(json.dumps({'port':pserver,'accounts':accounts}),'utf8')
 v=run(['dotnet','run','--project',r/'cong_cu/kiem_tra_tv1_client','--',fixture],cwd=r,env=os.environ.copy());print(v.stdout.decode('utf8',errors='replace'),flush=True);assert v.returncode==0,v.stderr.decode('utf8',errors='replace')
 check(True,'actual client service suite passes against same isolated server')
 verify_holiday_calendar(request,sql,check,tokens,accounts,bindir)
 previous_calendar=good('TV1_CONFIGURATION',{},manager,'read isolated calendar before restart check')
 previous_values=json.loads(previous_calendar['json'])
 saved_calendar=good('TV1_HOLIDAY_SAVE',{'dates':['2027-01-01'],'confirmed':True,'revision':previous_calendar['revision']},manager,'save calendar before server restart')
 server.kill();server.wait(timeout=10)
 server=subprocess.Popen(['dotnet',str(bindir/'ThuVienDAU.Server.dll'),'--port',str(pserver)],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=flags)
 for _ in range(80):
  try:request('PING');break
  except OSError:time.sleep(.1)
 else:raise RuntimeError('TCP server restart timeout')
 manager=login('QUAN_LY_THU_VIEN')
 after_restart=good('TV1_CONFIGURATION',{},manager,'read calendar after actual server restart')
 check(after_restart==saved_calendar,'server restart retains saved calendar and revision')
 good('TV1_HOLIDAY_SAVE',{'dates':previous_values['NgayLeTetMienPhat'],'confirmed':previous_values['DaXacNhanLichMienPhat'],'revision':after_restart['revision']},manager,'restore isolated calendar after restart check')
 (r/'kiem_tra/TV1_Merge_TCP.txt').write_text('25/11/2026 - TV1 merge with main; isolated synthetic MySQL/TCP only\n'+'\n'.join(logs)+'\n','utf8')
 print(f'PASS {len(logs)} server checks; fixture={work.name}',flush=True)
finally:
 if server:server.kill();server.wait(timeout=10)
 if dbproc:run([mysqlbin/'mysqladmin.exe','--no-defaults','--protocol=TCP','-h127.0.0.1',f'-P{pdb}','-uroot','shutdown']);dbproc.wait(timeout=20)
