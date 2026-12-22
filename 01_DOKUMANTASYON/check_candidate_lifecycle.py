"""Isolated candidate lifecycle with real local OIDC, using only a disposable database.

Usage: existing approved Python environment, script --stable-root <configured ERP root>.
Reads local credentials in memory; never copies or prints them. Requires managed stable
services already running. Does not initialize, migrate or restart ERP_Development.
"""
import argparse
from contextlib import closing
from datetime import datetime, timezone
import importlib.util
import json
import os
from pathlib import Path
import secrets
import socket
import subprocess
import sys
import time
from uuid import UUID, uuid4
import urllib.error
import pyodbc


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--stable-root',type=Path,required=True)
    args=parser.parse_args()
    stable=args.stable_root.resolve()
    candidate=Path(__file__).resolve().parents[1]
    if candidate==stable:
        raise RuntimeError('Candidate and stable root must differ')
    spec=importlib.util.spec_from_file_location('stable_development',stable/'05_DEV_ENVIRONMENT/development.py')
    dev=importlib.util.module_from_spec(spec);spec.loader.exec_module(dev)
    entries=json.loads(dev.STATE.read_text())
    if len(entries)!=3 or not all(dev.process_stamp(p['pid'])==p['stamp'] for p in entries):
        raise RuntimeError('Stable identity/services must already be running')
    cfg=dev.config()
    database='ERP_Phase3_Test_'+uuid4().hex
    odbc=dev.ODBC.replace('Database='+dev.DB+';','Database='+database+';')
    connection=dev.CONNECTION.replace('Database='+dev.DB+';','Database='+database+';')
    logs=stable/'.local/logs'; evidence=logs/'phase11-candidate-lifecycle.json'
    started=datetime.now(timezone.utc).isoformat()
    processes=[];created=False;passed=0;completed=False
    def check(ok,label):
        nonlocal passed
        if not ok:raise AssertionError(label)
        passed+=1;print('PASS candidate OIDC: '+label,flush=True)
    def sqlcmd(target,*extra):
        subprocess.run(['sqlcmd','-S',dev.SQL,'-E','-b','-d',target,*extra],check=True,stdout=subprocess.DEVNULL)
    def port():
        with socket.socket() as s:
            s.bind(('127.0.0.1',0));return s.getsockname()[1]
    apiport,aiport=port(),port()
    api=f'https://localhost:{apiport}';aibase=f'http://127.0.0.1:{aiport}'
    def spawn(name,command,cwd,env,url):
        with (logs/f'phase11-candidate-{name}.log').open('ab') as output:
            process=subprocess.Popen(command,cwd=cwd,env=env,stdin=subprocess.DEVNULL,stdout=output,stderr=output,creationflags=subprocess.CREATE_NO_WINDOW)
        processes.append(process)
        for _ in range(300):
            if process.poll() is not None:raise RuntimeError(name+' exited; inspect private log')
            try:dev.request(url,timeout=2);return process
            except (OSError,ValueError):time.sleep(.1)
        raise RuntimeError(name+' startup timeout')
    def stop_candidates():
        for p in reversed(processes):
            if p.poll() is None:p.terminate()
            p.wait(timeout=20)
        processes.clear()
    def snapshot():
        with closing(pyodbc.connect(odbc,autocommit=True)) as c:
            tables=('Products','Accounts','Invoices','InvoiceItems','StockMovements','AccountMovements','CashTransactions','PurchaseOrders','PurchaseOrderItems','GoodsReceipts','GoodsReceiptItems','AuditEvents','PaymentAllocations','InvoiceTerms','FinancialControls')
            counts={t:c.execute(f'SELECT COUNT(*) FROM [{t}]').fetchone()[0] for t in tables}
            for card,ledger,foreign,value,delta in [('Accounts','AccountMovements','AccountId','CurrentBalance','Amount'),('Products','StockMovements','ProductId','CurrentStock','Quantity')]:
                mismatch=c.execute(f'SELECT COUNT(*) FROM [{card}] a WHERE a.[{value}] <> COALESCE((SELECT SUM(m.[{delta}]) FROM [{ledger}] m WHERE m.TenantId=a.TenantId AND m.[{foreign}]=a.Id),0)').fetchone()[0]
                if mismatch:raise AssertionError('Ledger mismatch: '+card)
        return counts
    try:
        sqlcmd('master','-Q',f'CREATE DATABASE [{database}]');created=True
        sqlcmd(database,'-i',str(candidate/'02_VERITABANI/Database_Design_and_Scripts.sql'))
        sys.path.insert(0,str(candidate/'04_AI_MODULE'))
        from seed_synthetic_data import seed_database
        manifest=seed_database(odbc,UUID(cfg['tenant']),datetime.now(timezone.utc).date())
        ai_key=secrets.token_urlsafe(48)
        def start_candidates():
            env=os.environ.copy();env.update(ERP_AI_CONNECTION_STRING=odbc,ERP_AI_TENANT_KEYS=json.dumps({cfg['tenant']:ai_key}))
            spawn('ai',[sys.executable,'-m','uvicorn','main:create_app','--factory','--host','127.0.0.1','--port',str(aiport)],candidate/'04_AI_MODULE',env,aibase+'/health/live')
            env=os.environ.copy();env.update(ASPNETCORE_ENVIRONMENT='Development',ASPNETCORE_URLS=api,
                ASPNETCORE_Kestrel__Certificates__Default__Path=str(stable/'.local/https.pfx'),
                ASPNETCORE_Kestrel__Certificates__Default__Password=cfg['certificatePassword'],
                Jwt__Authority=dev.AUTHORITY,Jwt__Audience='erp-api',ConnectionStrings__ERP=connection,
                Ai__BaseUrl=aibase+'/',ApiDocs__Enabled='true',Ui__Enabled='false')
            env['Ai__TenantKeys__'+cfg['tenant']]=ai_key
            spawn('api',['dotnet',str(candidate/'03_BACKEND_SOURCE_CODE/ERP.WebAPI/bin/Debug/net8.0/ERP.WebAPI.dll')],candidate/'03_BACKEND_SOURCE_CODE/ERP.WebAPI',env,api+'/health/live')
        start_candidates()
        tokens={role:dev.login(role) for role in cfg['users']}
        headers=lambda role:{'Authorization':'Bearer '+tokens[role]}
        for role in tokens:
            web=dev.login(role,web=True)
            session=dev.request(api+'/api/session',headers={'Authorization':'Bearer '+web})
            check(role in session['roles'] and session['tenantId']==cfg['tenant'],'real CLI/web PKCE identity accepted: '+role)
        contract=dev.request(api+'/openapi/v1.json')
        check(sum(len(v) for v in contract['paths'].values())==48,'expanded contract contains 48 operations')
        def expect(path,status,data=None,role=None,method=None):
            try:dev.request(api+path,data,headers(role) if role else None,method=method)
            except urllib.error.HTTPError as e:check(e.code==status,'HTTP '+str(status)+' '+path)
            else:raise AssertionError('Expected HTTP '+str(status))
        expect('/api/cash-transactions',401)
        account=dev.request(api+'/api/accounts?pageSize=1',headers=headers('Viewer'))['items'][0]
        accountid=account['id'];before=account['currentBalance']
        payload={'number':'REAL-OIDC-COLLECTION','idempotencyKey':'REAL-OIDC-COLLECTION','accountId':accountid,'type':1,'transactionDate':datetime.now(timezone.utc).isoformat(),'amount':25,'description':'Synthetic isolated OIDC test'}
        expect('/api/cash-transactions',403,payload,'Viewer')
        draft=dev.request(api+'/api/cash-transactions',payload,headers('Operator'))
        edit={'value':{**payload,'amount':30},'rowVersion':draft['rowVersion']}
        draft=dev.request(api+'/api/cash-transactions/'+draft['id'],edit,headers('Operator'),method='PUT')
        check(draft['amount']==30 and draft['status']==1,'real Operator edits draft')
        base='/api/cash-transactions/'+draft['id']
        posted=dev.request(api+base+'/post',{'rowVersion':draft['rowVersion']},headers('Operator'))
        balance=dev.request(api+'/api/accounts/'+accountid,headers=headers('Viewer'))['currentBalance']
        check(round(before-balance,2)==30 and posted['status']==2,'collection decreases live account balance')
        expect('/api/accounts/'+accountid+'/statement',409,role='Viewer')
        statement=dev.request(api+'/api/v2/accounts/'+accountid+'/statement?pageSize=1',headers=headers('Viewer'))
        check(statement['closing']==balance and statement['movements']['totalCount']>1,'v2 includes invoice and cash ledger totals')
        cancelled=dev.request(api+base+'/cancel',{'rowVersion':posted['rowVersion']},headers('Admin'))
        dev.request(api+base+'/cancel',{'rowVersion':posted['rowVersion']},headers('Admin'))
        balance=dev.request(api+'/api/accounts/'+accountid,headers=headers('Viewer'))['currentBalance']
        check(cancelled['status']==3 and balance==before,'Admin reversal restores balance; retry has no effect')
        for role in tokens:
            page=dev.request(api+'/api/cash-transactions?status=3',headers=headers(role))
            check(page['totalCount']==1,'three-role cash read: '+role)
        mrp=dev.request(api+'/api/mrp/suggestions',{'items':[{'productId':manifest['products'][0],'leadTimeDays':7,'confirmedIncomingQuantity':0}]},headers('Operator'))
        check(len(mrp['suggestions'])==1,'candidate SQL/Python/MRP with real token')
        from candidate_professional_checks import run as professional_checks
        professional_checks(api,dev,tokens,manifest,cfg,check,expect,headers)
        before_restart=snapshot()
        stop_candidates();start_candidates()
        check(snapshot()==before_restart,'candidate API/AI restart preserves all fifteen table counts and ledger consistency')
        token=dev.login('Admin')
        retained=dev.request(api+base,headers={'Authorization':'Bearer '+token})
        check(retained['status']==3,'cash document survives restart with fresh real token')
        sqlcmd(database,'-Q','DBCC CHECKDB WITH NO_INFOMSGS;')
        with closing(pyodbc.connect(odbc,autocommit=True)) as c:
            cursor=c.execute('DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS')
            while True:
                if cursor.description and cursor.fetchall():
                    raise AssertionError('Constraint violations')
                if not cursor.nextset():break
        check(True,'temporary database integrity and constraints checked')
        completed=True
    finally:
        stop_candidates()
        cleaned=False
        if created:
            pyodbc.pooling=False
            sqlcmd('master','-Q',f'ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];')
            with closing(pyodbc.connect(dev.ODBC.replace('Database='+dev.DB+';','Database=master;'),autocommit=True)) as c:
                cleaned=c.execute('SELECT DB_ID(?)',database).fetchone()[0] is None
            if not cleaned:raise RuntimeError('Candidate database cleanup failed')
        unchanged=all(dev.process_stamp(p['pid'])==p['stamp'] for p in entries)
        evidence.write_text(json.dumps({'startedAtUtc':started,'finishedAtUtc':datetime.now(timezone.utc).isoformat(),
            'checks':passed,'expectedChecks':32,'passed':completed and passed==32 and cleaned and unchanged,
            'database':database,'databaseRemoved':cleaned,'stableServicesUnchanged':unchanged,
            'permanentDatabaseMigrated':False},indent=2),encoding='utf-8')
    if passed!=32 or not unchanged:raise AssertionError('Candidate lifecycle incomplete: '+str(passed))
    print('SUCCESS: 32 isolated real OIDC/lifecycle checks; temporary DB removed; stable services unchanged')

if __name__=='__main__':main()
