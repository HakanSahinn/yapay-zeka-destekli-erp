"""Windows-only persistent, loopback development environment. No production targets."""
import argparse
import base64
import ctypes
import hashlib
import html.parser
import http.cookiejar
import json
import os
from pathlib import Path
import secrets
import socket
import ssl
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from uuid import UUID, uuid5

ROOT = Path(__file__).resolve().parent.parent
LOCAL = ROOT / '.local'
CONFIG = LOCAL / 'development.json'
STATE = LOCAL / 'processes.json'
DB = 'ERP_Development'
SQL = r'(localdb)\MSSQLLocalDB'
AUTHORITY = 'https://localhost:8443/realms/ERP-demo'
API = 'https://localhost:7043'
CONNECTION = f'Server={SQL};Database={DB};Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True'
ODBC = f'Driver={{ODBC Driver 18 for SQL Server}};Server={SQL};Database={DB};Trusted_Connection=yes;Encrypt=yes;TrustServerCertificate=yes'
PYTHON = ROOT / '04_AI_MODULE/.venv/Scripts/python.exe'


def save(path, data):
    path.write_text(json.dumps(data, indent=2), encoding='utf-8')


def config():
    return json.loads(CONFIG.read_text(encoding='utf-8'))


def tls_context():
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
    context.load_verify_locations(cadata=ssl.DER_cert_to_PEM_cert((LOCAL / 'https.cer').read_bytes()))
    return context


def run(args, **kwargs):
    return subprocess.run([str(a) for a in args], check=True, **kwargs)


def sql(query):
    run(['sqlcmd', '-S', SQL, '-E', '-b', '-d', 'master', '-Q', query])


def initialize():
    LOCAL.mkdir(exist_ok=True)
    identity = subprocess.check_output(['whoami'], text=True).strip()
    run(['icacls', str(LOCAL), '/inheritance:r', '/grant:r', f'{identity}:(OI)(CI)F', 'SYSTEM:(OI)(CI)F'], stdout=subprocess.DEVNULL)
    if not CONFIG.exists():
        save(CONFIG, {'tenant': secrets_uuid(), 'serviceKey': secrets.token_urlsafe(48),
                      'certificatePassword': secrets.token_urlsafe(32),
                      'bootstrapPassword': secrets.token_urlsafe(32),
                      'users': {role: {'username': 'demo-' + role.lower(), 'password': secrets.token_urlsafe(24)}
                                for role in ('Admin', 'Operator', 'Viewer')}})
    cfg = config()
    if not (LOCAL / 'https.pfx').exists():
        run(['dotnet', 'dev-certs', 'https', '--trust'])
        run(['dotnet', 'dev-certs', 'https', '--export-path', LOCAL / 'https.pfx', '--password', cfg['certificatePassword']], stdout=subprocess.DEVNULL)
    run(['powershell', '-NoProfile', '-Command',
         "$c=Get-Content .local/development.json -Raw | ConvertFrom-Json; "
         "$x=[System.Security.Cryptography.X509Certificates.X509Certificate2]::new("
         "(Join-Path (Get-Location) '.local/https.pfx'),$c.certificatePassword); "
         "[IO.File]::WriteAllBytes((Join-Path (Get-Location) '.local/https.cer'),"
         "$x.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))"], cwd=ROOT)
    sql(f"IF DB_ID(N'{DB}') IS NULL CREATE DATABASE [{DB}]")
    run(['sqlcmd', '-S', SQL, '-E', '-b', '-d', DB, '-i', ROOT / '02_VERITABANI/Database_Design_and_Scripts.sql'])
    sys.path.insert(0, str(ROOT / '04_AI_MODULE'))
    import pyodbc
    from contextlib import closing
    tenant = UUID(cfg['tenant'])
    manifest_path = LOCAL / 'seed-manifest.json'
    with closing(pyodbc.connect(ODBC, autocommit=True)) as c:
        existing = c.execute('SELECT COUNT(*) FROM Products WHERE TenantId=?', str(tenant)).fetchone()[0]
    if not manifest_path.exists():
        if existing:
            raise RuntimeError('Tenant already contains data without a seed manifest; refusing to overwrite.')
        write_demo(tenant)
    elif not existing:
        raise RuntimeError('Manifest exists but demo data is missing; refusing automatic reseed.')
    write_realm(cfg)
    print('Development database, controlled demo data and local configuration ready. Secrets are in .local/development.json.')


def write_demo(tenant, replace=False):
    """Kurgusal demo firmasını dünkü satışlara kadar yazar."""
    sys.path.insert(0, str(ROOT / '04_AI_MODULE'))
    import business_day
    from demo_company import build_company, write_company
    manifest = write_company(ODBC, build_company(tenant, business_day.today()), replace)
    save(LOCAL / 'seed-manifest.json', manifest)
    return manifest


def refresh_demo():
    """Sunumdan önce demo verisini bugüne getirir: tam yedek alır, demo firmasının kayıtlarını silip yeniden kurar."""
    from backup_restore import backup
    path = backup()
    manifest = write_demo(UUID(config()['tenant']), replace=True)
    print('Verified backup: ' + str(path))
    print('Demo company rebuilt; sales run from ' + manifest['start_date'] + ' to ' + manifest['end_date'] + '.')


def secrets_uuid():
    from uuid import uuid4
    return str(uuid4())


def write_realm(cfg):
    runtime = LOCAL / 'runtime/keycloak-26.8.2'
    if not (runtime / 'bin/kc.bat').exists():
        raise RuntimeError('Install the approved portable Keycloak distribution first.')
    destination = runtime / 'data/import'
    destination.mkdir(parents=True, exist_ok=True)
    mappers = [
        {'name': 'tenant', 'protocol': 'openid-connect', 'protocolMapper': 'oidc-usermodel-attribute-mapper',
         'config': {'user.attribute': 'tenant_id', 'claim.name': 'tenant_id', 'jsonType.label': 'String', 'access.token.claim': 'true'}},
        {'name': 'erp-role', 'protocol': 'openid-connect', 'protocolMapper': 'oidc-usermodel-realm-role-mapper',
         'config': {'claim.name': 'role', 'jsonType.label': 'String', 'multivalued': 'true', 'access.token.claim': 'true'}},
        {'name': 'erp-audience', 'protocol': 'openid-connect', 'protocolMapper': 'oidc-audience-mapper',
         'config': {'included.custom.audience': 'erp-api', 'access.token.claim': 'true'}}]
    realm = {'realm': 'ERP-demo', 'enabled': True, 'sslRequired': 'all',
             'registrationAllowed': False, 'resetPasswordAllowed': False,
             'roles': {'realm': [{'name': role} for role in cfg['users']]},
             'clients': [{'clientId': 'erp-demo-cli', 'enabled': True, 'publicClient': True,
                          'standardFlowEnabled': True, 'directAccessGrantsEnabled': False,
                          'redirectUris': ['http://127.0.0.1:8765/callback'],
                          'attributes': {'pkce.code.challenge.method': 'S256'}, 'fullScopeAllowed': True,
                          'protocol': 'openid-connect', 'protocolMappers': mappers}],
             'users': [{'id': str(uuid5(UUID(cfg['tenant']), role)), 'username': user['username'],
                        'enabled': True, 'emailVerified': True, 'firstName': 'Demo', 'lastName': role,
                        'email': user['username'] + '@example.invalid',
                        'attributes': {'tenant_id': [cfg['tenant']]}, 'realmRoles': [role],
                        'credentials': [{'type': 'password', 'value': user['password'], 'temporary': False}]}
                       for role, user in cfg['users'].items()]}
    save(destination / 'ERP-demo-realm.json', realm)


def web_client(cfg):
    write_realm(cfg)
    realm = json.loads((LOCAL / 'runtime/keycloak-26.8.2/data/import/ERP-demo-realm.json').read_text())
    client = dict(realm['clients'][0])
    client.update(clientId='erp-web', redirectUris=[API + '/auth/callback'], webOrigins=[API],
                  attributes={'pkce.code.challenge.method': 'S256', 'post.logout.redirect.uris': API + '/'})
    realm['clients'].append(client)
    save(LOCAL / 'runtime/keycloak-26.8.2/data/import/ERP-demo-realm.json', realm)
    body = urllib.parse.urlencode({'grant_type': 'password', 'client_id': 'admin-cli',
        'username': 'erp-bootstrap', 'password': cfg['bootstrapPassword']}).encode()
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPSHandler(context=tls_context()))
    with opener.open('https://localhost:8443/realms/master/protocol/openid-connect/token', body, timeout=20) as response:
        token = json.load(response)['access_token']
    headers = {'Authorization': 'Bearer ' + token, 'Content-Type': 'application/json'}
    endpoint = 'https://localhost:8443/admin/realms/ERP-demo/clients'
    with opener.open(urllib.request.Request(endpoint + '?clientId=erp-web', headers=headers), timeout=20) as response:
        clients = json.load(response)
    target = endpoint + '/' + clients[0]['id'] if clients else endpoint
    with opener.open(urllib.request.Request(target, data=json.dumps(client).encode(), headers=headers,
                    method='PUT' if clients else 'POST'), timeout=20) as response:
        response.read()
    print('Managed erp-web PKCE client ready.', flush=True)


def process_stamp(pid):
    from ctypes import wintypes
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    kernel.OpenProcess.restype = wintypes.HANDLE
    kernel.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
    kernel.GetProcessTimes.argtypes = [wintypes.HANDLE] + [ctypes.POINTER(wintypes.FILETIME)] * 4
    kernel.CloseHandle.argtypes = [wintypes.HANDLE]
    handle = kernel.OpenProcess(0x1000, False, pid)
    if not handle:
        return None
    values = [wintypes.FILETIME() for _ in range(4)]
    try:
        if not kernel.GetProcessTimes(handle, *(ctypes.byref(v) for v in values)):
            return None
        return (values[0].dwHighDateTime << 32) | values[0].dwLowDateTime
    finally:
        kernel.CloseHandle(handle)


def request(url, data=None, headers=None, timeout=65, method=None):
    body = None if data is None else json.dumps(data).encode()
    req = urllib.request.Request(url, data=body, headers=headers or {}, method=method)
    if data is not None:
        req.add_header('Content-Type', 'application/json')
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPSHandler(context=tls_context()))
    with opener.open(req, timeout=timeout) as response:
        return json.load(response)


def wait_for(url, process):
    deadline = time.monotonic() + 180
    next_notice = time.monotonic() + 15
    while time.monotonic() < deadline:
        if process.poll() is not None:
            raise RuntimeError('Service exited; inspect .local/logs.')
        try:
            request(url, timeout=3)
            return
        except (OSError, ValueError) as error:
            if time.monotonic() >= next_notice:
                print('Waiting for local service: ' + str(error), flush=True)
                next_notice = time.monotonic() + 30
            time.sleep(1)
    raise RuntimeError('Service startup timed out; inspect .local/logs.')


def start():
    cfg = config()
    if STATE.exists():
        entries = json.loads(STATE.read_text())
        if any(process_stamp(p['pid']) == p['stamp'] for p in entries):
            raise RuntimeError('Managed services already running; use stop before start.')
    for port in (7043, 8000, 8443, 9000):
        with socket.socket() as s:
            s.bind(('127.0.0.1', port))
    logs = LOCAL / 'logs'
    logs.mkdir(exist_ok=True)
    entries = []

    def spawn(name, args, env, cwd, url):
        with (logs / (name + '.log')).open('ab') as log:
            p = subprocess.Popen([str(a) for a in args], cwd=cwd, env=env,
                                 stdin=subprocess.DEVNULL, stdout=log, stderr=log,
                                 creationflags=subprocess.CREATE_NO_WINDOW)
        stamp = process_stamp(p.pid)
        if stamp is None:
            raise RuntimeError('Could not identify service process.')
        entries.append({'name': name, 'pid': p.pid, 'stamp': stamp})
        save(STATE, entries)
        wait_for(url, p)
        print(name + ' ready', flush=True)

    try:
        env = os.environ.copy()
        jdks = list((LOCAL / 'runtime').glob('jdk-25*'))
        if len(jdks) != 1:
            raise RuntimeError('Exactly one portable Java 25 directory is required.')
        env.update(JAVA_HOME=str(jdks[0]), KC_BOOTSTRAP_ADMIN_USERNAME='erp-bootstrap',
                   KC_BOOTSTRAP_ADMIN_PASSWORD=cfg['bootstrapPassword'],
                   KC_HTTPS_KEY_STORE_FILE=str(LOCAL / 'https.pfx'),
                   KC_HTTPS_KEY_STORE_PASSWORD=cfg['certificatePassword'], KC_HTTPS_KEY_STORE_TYPE='PKCS12',
                   KC_HOSTNAME='https://localhost:8443', KC_HTTP_ENABLED='false', KC_HTTP_HOST='127.0.0.1',
                   KC_HTTPS_PORT='8443', KC_HTTP_MANAGEMENT_HOST='127.0.0.1', KC_DB='dev-file', KC_CACHE='local')
        kc = LOCAL / 'runtime/keycloak-26.8.2'
        spawn('keycloak', [os.environ['COMSPEC'], '/c', str(kc / 'bin/kc.bat'), 'start', '--import-realm'], env, kc,
              AUTHORITY + '/.well-known/openid-configuration')
        web_client(cfg)
        env = os.environ.copy()
        env.update(ERP_AI_CONNECTION_STRING=ODBC, ERP_AI_TENANT_KEYS=json.dumps({cfg['tenant']: cfg['serviceKey']}))
        spawn('ai', [PYTHON, '-m', 'uvicorn', 'main:create_app', '--factory', '--host', '127.0.0.1', '--port', '8000', '--workers', '1'],
              env, ROOT / '04_AI_MODULE', 'http://127.0.0.1:8000/health/live')
        env = os.environ.copy()
        env.update(ASPNETCORE_ENVIRONMENT='Development', ASPNETCORE_URLS=API,
                   ASPNETCORE_Kestrel__Certificates__Default__Path=str(LOCAL / 'https.pfx'),
                   ASPNETCORE_Kestrel__Certificates__Default__Password=cfg['certificatePassword'],
                   Jwt__Authority=AUTHORITY, Jwt__Audience='erp-api', ConnectionStrings__ERP=CONNECTION,
                   Ai__BaseUrl='http://127.0.0.1:8000/')
        env['ApiDocs__Enabled'] = 'true'
        env['Ui__Enabled'] = 'true'
        env['Ui__Directory'] = str(ROOT / '06_FRONTEND/dist')
        env['Ai__TenantKeys__' + cfg['tenant']] = cfg['serviceKey']
        backend = ROOT / '03_BACKEND_SOURCE_CODE/ERP.WebAPI'
        spawn('backend', ['dotnet', backend / 'bin/Debug/net8.0/ERP.WebAPI.dll'], env, backend, API + '/health/live')
    except BaseException:
        stop()
        raise


def stop():
    if not STATE.exists():
        print('No managed service state.')
        return
    entries = json.loads(STATE.read_text())
    failed = []
    for p in reversed(entries):
        if process_stamp(p['pid']) == p['stamp']:
            result = subprocess.run(['taskkill', '/PID', str(p['pid']), '/T', '/F'], capture_output=True)
            if result.returncode and process_stamp(p['pid']) == p['stamp']:
                failed.append(p)
    if failed:
        save(STATE, failed)
        raise RuntimeError('Could not stop all managed services; state retained.')
    STATE.unlink()
    print('Managed services stopped. Database, identity store and secrets retained.')


class LoginForm(html.parser.HTMLParser):
    action = None

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == 'form' and attrs.get('id') == 'kc-form-login':
            self.action = attrs['action']


class Callback(Exception):
    pass


class CaptureRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if newurl.startswith(('http://127.0.0.1:8765/callback?', API + '/auth/callback?')):
            raise Callback(newurl)
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def login(role, web=False):
    """Real Keycloak authorization code + S256 PKCE, using its hosted login form."""
    cfg = config()
    verifier = secrets.token_urlsafe(48)
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).decode().rstrip('=')
    state = secrets.token_urlsafe(24)
    params = {'client_id': 'erp-web' if web else 'erp-demo-cli', 'redirect_uri': API + '/auth/callback' if web else 'http://127.0.0.1:8765/callback',
              'response_type': 'code', 'scope': 'openid', 'state': state,
              'code_challenge': challenge, 'code_challenge_method': 'S256'}
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPSHandler(context=tls_context()),
                                        urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()), CaptureRedirect())
    with opener.open(AUTHORITY + '/protocol/openid-connect/auth?' + urllib.parse.urlencode(params), timeout=20) as r:
        form = LoginForm()
        form.feed(r.read().decode())
    if not form.action or not form.action.startswith(AUTHORITY + '/'):
        raise RuntimeError('Unexpected OIDC login form.')
    user = cfg['users'][role]
    try:
        with opener.open(form.action, urllib.parse.urlencode(user).encode(), timeout=20) as r:
            r.read()
    except Callback as cb:
        values = urllib.parse.parse_qs(urllib.parse.urlsplit(str(cb)).query)
        if values.get('state') != [state] or 'code' not in values:
            raise RuntimeError('OIDC state/code validation failed.')
    else:
        raise RuntimeError('OIDC login did not return an authorization code.')
    body = urllib.parse.urlencode({'grant_type': 'authorization_code', 'client_id': params['client_id'],
                                  'code': values['code'][0], 'redirect_uri': params['redirect_uri'],
                                  'code_verifier': verifier}).encode()
    token_request = urllib.request.Request(AUTHORITY + '/protocol/openid-connect/token', body, headers={'Origin': API} if web else {})
    with opener.open(token_request, timeout=20) as r:
        if web:
            assert r.headers.get('Access-Control-Allow-Origin') == API, 'Web client token CORS origin mismatch'
        return json.load(r)['access_token']


def check():
    cfg = config()
    manifest = json.loads((LOCAL / 'seed-manifest.json').read_text())
    tokens = {role: login(role) for role in cfg['users']}
    headers = lambda role: {'Authorization': 'Bearer ' + tokens[role]}
    for role in cfg['users']:
        web_token = login(role, web=True)
        web_session = request(API + '/api/session', headers={'Authorization': 'Bearer ' + web_token})
        assert role in web_session['roles'] and web_session['tenantId'].lower() == cfg['tenant'].lower()
        assert web_session['subject'] == token_subject(tokens[role])
    html_request = urllib.request.Request(API + '/')
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPSHandler(context=tls_context()))
    with opener.open(html_request, timeout=20) as response:
        assert response.status == 200 and 'Rota ERP' in response.read().decode()
        assert 'unsafe-inline' not in response.headers['Content-Security-Policy']
    product = manifest['check_product']
    contract = request(API + '/openapi/v1.json')
    assert request(API + '/health/ready')['status'] == 'ready'
    assert contract['openapi'] == '3.0.3' and sum(len(item) for item in contract['paths'].values()) == 57
    products = [request(API + '/api/products/' + product, headers=headers(role)) for role in tokens]
    assert len({str(p['currentStock']) for p in products}) == 1
    def expect_status(url, status, data=None, auth=None, method=None):
        try:
            request(url, data, auth, method=method)
        except urllib.error.HTTPError as e:
            assert e.code == status, (e.code, status)
        else:
            raise AssertionError('Expected HTTP ' + str(status))
    expect_status(API + '/api/products/' + product, 401)
    expect_status(API + '/api/products/' + product, 401, auth={'Authorization': 'Bearer invalid-token'})
    mrp = {'items': [{'productId': product, 'leadTimeDays': 30, 'confirmedIncomingQuantity': 0}]}
    expect_status(API + '/api/mrp/suggestions', 403, mrp, headers('Viewer'))
    mrp_result = request(API + '/api/mrp/suggestions', mrp, headers('Operator'))
    suffix = secrets.token_hex(8)
    invoice = request(API + '/api/invoices', {
        'number': 'DEV-' + suffix, 'idempotencyKey': 'DEV-' + suffix,
        'accountId': manifest['check_account'], 'type': 2,
        'invoiceDate': datetime.now(timezone.utc).isoformat(),
        'items': [{'productId': product, 'quantity': 1, 'unitPrice': 1, 'taxRate': 20}]}, headers('Admin'))
    edit_value = {key: invoice[key] for key in ('number', 'idempotencyKey', 'accountId', 'type', 'invoiceDate')}
    edit_value['items'] = [{'productId': product, 'quantity': 2, 'unitPrice': 1, 'taxRate': 20}]
    edit = {'value': edit_value, 'rowVersion': invoice['rowVersion']}
    expect_status(API + '/api/invoices/' + invoice['id'], 403, edit, headers('Viewer'), method='PUT')
    old_version = invoice['rowVersion']
    invoice = request(API + '/api/invoices/' + invoice['id'], edit, headers('Operator'), method='PUT')
    assert invoice['items'][0]['quantity'] == 2 and invoice['grandTotal'] == 2.4
    assert invoice['rowVersion'] != old_version
    expect_status(API + '/api/invoices/' + invoice['id'], 409, edit, headers('Admin'), method='PUT')
    posted = request(API + '/api/invoices/' + invoice['id'] + '/post', {'rowVersion': invoice['rowVersion']}, headers('Operator'))
    cancelled = request(API + '/api/invoices/' + invoice['id'] + '/cancel', {'rowVersion': posted['rowVersion']}, headers('Admin'))
    assert cancelled['status'] == 3
    after = request(API + '/api/products/' + product, headers=headers('Viewer'))
    assert after['currentStock'] == products[0]['currentStock']
    account_id = invoice['accountId']
    from decimal import Decimal
    original_balance = request(API + '/api/accounts/' + account_id, headers=headers('Viewer'))['currentBalance']
    cash_ids = []
    for cash_type, sign in ((1, -1), (2, 1)):
        key = 'DEV-CASH-' + str(cash_type) + '-' + suffix
        payload = {'number': key, 'idempotencyKey': key, 'accountId': account_id, 'type': cash_type,
                   'transactionDate': datetime.now(timezone.utc).isoformat(), 'amount': 2.5,
                   'description': 'Synthetic general regression; reversed in same run'}
        expect_status(API + '/api/cash-transactions', 403, payload, headers('Viewer'))
        draft_cash = request(API + '/api/cash-transactions', payload, headers('Admin'))
        cash_url = API + '/api/cash-transactions/' + draft_cash['id']
        posted_cash = request(cash_url + '/post', {'rowVersion': draft_cash['rowVersion']}, headers('Operator'))
        current = request(API + '/api/accounts/' + account_id, headers=headers('Viewer'))['currentBalance']
        assert Decimal(str(current)) == Decimal(str(original_balance)) + Decimal('2.5') * sign
        cancelled_cash = request(cash_url + '/cancel', {'rowVersion': posted_cash['rowVersion']}, headers('Admin'))
        request(cash_url + '/cancel', {'rowVersion': posted_cash['rowVersion']}, headers('Operator'))
        assert cancelled_cash['status'] == 3
        assert request(API + '/api/accounts/' + account_id, headers=headers('Viewer'))['currentBalance'] == original_balance
        cash_ids.append(cancelled_cash['id'])
    expect_status(API + '/api/accounts/' + account_id + '/statement', 409, auth=headers('Viewer'))
    expect_status(API + '/api/products/' + product + '/movements', 409, auth=headers('Viewer'))
    assert request(API + '/api/products/' + product, headers=headers('Viewer'))['currentStock'] == after['currentStock']
    for role in tokens:
        for path in ('/api/products?pageSize=2&sort=code', '/api/accounts?pageSize=2&sort=balance',
                     '/api/invoices?pageSize=2&sort=date&desc=true'):
            page = request(API + path, headers=headers(role))
            assert page['page'] == 1 and page['pageSize'] == 2 and len(page['items']) <= 2
            assert page['totalCount'] > 0
        overview = request(API + '/api/overview', headers=headers(role))
        product_page = request(API + '/api/products?pageSize=1', headers=headers(role))
        assert overview['productCount'] == product_page['totalCount']
        assert overview['productCount'] >= len(manifest['products'])
        stock_statement = request(API + '/api/v2/products/' + product + '/movements?pageSize=2', headers=headers(role))
        assert stock_statement['closing'] == after['currentStock']
        account_statement = request(API + '/api/v2/accounts/' + account_id + '/statement?pageSize=2', headers=headers(role))
        account_view = request(API + '/api/accounts/' + account_id, headers=headers(role))
        assert account_statement['closing'] == account_view['currentBalance']
    summary = {'phase11Payments': True, 'cashTransactions': cash_ids, 'phase10Contract': True, 'phase7WebClient': True, 'phase7Hosting': True, 'phase6ReadModels': True, 'phase6DraftEdit': True, 'checkedAtUtc': datetime.now(timezone.utc).isoformat(), 'database': DB, 'tenant': cfg['tenant'],
               'oidc': AUTHORITY, 'flow': 'authorization_code_pkce_S256', 'roles': list(tokens),
               'subjects': {role: token_subject(token) for role, token in tokens.items()},
               'unauthenticated': 401, 'viewerWrite': 403, 'invoice': cancelled['id'],
               'invoiceStatus': cancelled['status'], 'stockBefore': products[0]['currentStock'],
               'stockAfter': after['currentStock'], 'databaseSnapshot': database_snapshot(cfg['tenant']), 'mrp': mrp_result}
    save(LOCAL / 'last-check.json', summary)
    print('PASS: real OIDC PKCE login for three roles, 401/403, draft edit, paged lists/statements/overview, invoice post/cancel, stock restoration, collection/payment reversals, v2 statements and live MRP.')


def token_subject(token):
    part = token.split('.')[1]
    return json.loads(base64.urlsafe_b64decode(part + '=' * (-len(part) % 4)))['sub']


def database_snapshot(tenant):
    import pyodbc
    from contextlib import closing
    with closing(pyodbc.connect(ODBC, autocommit=True)) as c:
        counts = {table: c.execute(f'SELECT COUNT(*) FROM [{table}] WHERE TenantId=?', tenant).fetchone()[0]
                  for table in ('Products', 'Accounts', 'Invoices', 'InvoiceItems', 'StockMovements', 'AccountMovements', 'CashTransactions', 'PurchaseOrders', 'PurchaseOrderItems', 'GoodsReceipts', 'GoodsReceiptItems', 'AuditEvents', 'PaymentAllocations', 'InvoiceTerms', 'FinancialControls', 'StockAlerts')}
        for table, movements, foreign, summary, amount in (
                ('Products', 'StockMovements', 'ProductId', 'CurrentStock', 'Quantity'),
                ('Accounts', 'AccountMovements', 'AccountId', 'CurrentBalance', 'Amount')):
            mismatch = c.execute(f'''SELECT COUNT(*) FROM [{table}] p WHERE p.TenantId=? AND p.[{summary}] <>
                COALESCE((SELECT SUM(m.[{amount}]) FROM [{movements}] m WHERE m.TenantId=p.TenantId AND m.[{foreign}]=p.Id),0)''', tenant).fetchone()[0]
            assert mismatch == 0, 'Ledger summary mismatch: ' + table
    return counts


def verify_restart():
    previous = json.loads((LOCAL / 'last-check.json').read_text())
    cfg = config()
    assert previous['tenant'] == cfg['tenant']
    assert previous['databaseSnapshot'] == database_snapshot(cfg['tenant'])
    for role in cfg['users']:
        token = login(role)
        assert token_subject(token) == previous['subjects'][role]
        headers = {'Authorization': 'Bearer ' + token}
        invoice = request(API + '/api/invoices/' + previous['invoice'], headers=headers)
        assert invoice['status'] == 3
        for cash_id in previous['cashTransactions']:
            cash = request(API + '/api/cash-transactions/' + cash_id, headers=headers)
            assert cash['status'] == 3
    previous['restartVerifiedAtUtc'] = datetime.now(timezone.utc).isoformat()
    save(LOCAL / 'last-check.json', previous)
    print('PASS: existing invoice, cash documents, tenant, three users and credentials persisted across service restart.')


def status():
    entries = json.loads(STATE.read_text()) if STATE.exists() else []
    for entry in entries:
        alive = process_stamp(entry['pid']) == entry['stamp']
        print(entry['name'] + ': ' + ('running' if alive else 'stopped'))
    if not entries:
        print('No managed services running.')
    print('API: ' + API + ' | Identity: https://localhost:8443 | AI: http://127.0.0.1:8000')
    print('Database: ' + DB + ' (retained independently of service state)')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action', choices=['initialize', 'refresh_demo', 'start', 'stop', 'check', 'verify_restart', 'status'])
    args = parser.parse_args()
    import msvcrt
    LOCAL.mkdir(exist_ok=True)
    with (LOCAL / 'operation.lock').open('a+b') as operation:
        operation.write(b'0')
        operation.flush()
        operation.seek(0)
        try:
            msvcrt.locking(operation.fileno(), msvcrt.LK_NBLCK, 1)
        except OSError:
            raise SystemExit('Another development operation is running; wait until it finishes.')
        try:
            globals()[args.action]()
        finally:
            operation.seek(0)
            msvcrt.locking(operation.fileno(), msvcrt.LK_UNLCK, 1)
