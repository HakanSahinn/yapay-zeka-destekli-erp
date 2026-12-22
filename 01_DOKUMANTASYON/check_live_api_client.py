import importlib.util
import json
import os
from pathlib import Path
import secrets
import socket
import ssl
import subprocess
import sys
import time
from contextlib import closing
from datetime import datetime,timezone
from uuid import uuid4
import pyodbc

ROOT=Path(__file__).resolve().parents[1]
def module(name,path):
    spec=importlib.util.spec_from_file_location(name,path);m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m);return m
def main():
    if os.environ.get('PYTHONOPTIMIZE'):raise RuntimeError('Python assertions must be enabled')
    dev=module('client_dev',ROOT/'05_DEV_ENVIRONMENT/development.py');backup=module('client_backup',ROOT/'05_DEV_ENVIRONMENT/backup_restore.py')
    cfg=dev.config();entries=json.loads(dev.STATE.read_text());columns,before=backup.snapshot(dev.DB)
    if len(entries)!=3 or not all(dev.process_stamp(p['pid'])==p['stamp'] for p in entries):raise RuntimeError('Managed services must be running')
    database='ERP_Phase3_Test_'+uuid4().hex
    odbc=dev.ODBC.replace('Database='+dev.DB+';','Database='+database+';');connection=dev.CONNECTION.replace('Database='+dev.DB+';','Database='+database+';')
    logs=ROOT/'.local/logs';processes=[];created=False;passed=False
    evidence={'startedAtUtc':datetime.now(timezone.utc).isoformat(),'database':database,'passed':False,'databaseRemoved':False}
    def sql(database,*args):subprocess.run(['sqlcmd','-S',dev.SQL,'-E','-b','-d',database,*args],check=True,stdout=subprocess.DEVNULL)
    def port():
        with socket.socket() as sock:sock.bind(('127.0.0.1',0));return sock.getsockname()[1]
    def spawn(name,command,cwd,env,url):
        with (logs/('api-client-'+name+'.log')).open('ab') as output:
            process=subprocess.Popen(command,cwd=cwd,env=env,stdin=subprocess.DEVNULL,stdout=output,stderr=output,creationflags=subprocess.CREATE_NO_WINDOW)
        processes.append(process)
        for _ in range(300):
            if process.poll() is not None:raise RuntimeError(name+' exited; inspect private log')
            try:dev.request(url,timeout=2);return
            except (OSError,ValueError):time.sleep(.1)
        raise RuntimeError(name+' startup timeout')
    try:
        sql('master','-Q',f'CREATE DATABASE [{database}]');created=True
        sql(database,'-i',str(ROOT/'02_VERITABANI/Database_Design_and_Scripts.sql'))
        seed_env=os.environ.copy();seed_env['ERP_AI_SEED_CONNECTION_STRING']=odbc
        seeded=subprocess.run([sys.executable,str(ROOT/'04_AI_MODULE/seed_synthetic_data.py'),'--tenant',cfg['tenant'],'--apply'],env=seed_env,check=True,capture_output=True,text=True,timeout=120)
        manifest=json.loads(seeded.stdout)
        evidence['seedProcessExitedBeforeWorkflow']=True
        apiport,aiport=port(),port();api=f'https://localhost:{apiport}';ai=f'http://127.0.0.1:{aiport}';key=secrets.token_urlsafe(48)
        env=os.environ.copy();env.update(ERP_AI_CONNECTION_STRING=odbc,ERP_AI_TENANT_KEYS=json.dumps({cfg['tenant']:key}))
        spawn('ai',[sys.executable,'-m','uvicorn','main:create_app','--factory','--host','127.0.0.1','--port',str(aiport)],ROOT/'04_AI_MODULE',env,ai+'/health/live')
        env=os.environ.copy();env.update(ASPNETCORE_ENVIRONMENT='Development',ASPNETCORE_URLS=api,ASPNETCORE_Kestrel__Certificates__Default__Path=str(ROOT/'.local/https.pfx'),ASPNETCORE_Kestrel__Certificates__Default__Password=cfg['certificatePassword'],Jwt__Authority=dev.AUTHORITY,Jwt__Audience='erp-api',ConnectionStrings__ERP=connection,Ai__BaseUrl=ai+'/',ApiDocs__Enabled='true',Ui__Enabled='false')
        env['Ai__TenantKeys__'+cfg['tenant']]=key
        spawn('api',['dotnet',str(ROOT/'03_BACKEND_SOURCE_CODE/ERP.WebAPI/bin/Debug/net8.0/ERP.WebAPI.dll')],ROOT/'03_BACKEND_SOURCE_CODE/ERP.WebAPI',env,api+'/health/ready')
        pem=ROOT/'.local/client-test-ca.pem';pem.write_text(ssl.DER_cert_to_PEM_cert((ROOT/'.local/https.cer').read_bytes()),encoding='ascii')
        env=os.environ.copy();env.update(NODE_EXTRA_CA_CERTS=str(pem),ERP_CLIENT_TEST_API=api,ERP_CLIENT_TEST_PRODUCT=manifest['products'][0])
        for role in ('Admin','Operator','Viewer'):env['ERP_CLIENT_TEST_'+role.upper()]=dev.login(role)
        output=ROOT/'.local/live-api-client-tests.json'
        subprocess.run(['npm.cmd','test','--','src/live-api.test.ts','--reporter=default','--reporter=json','--outputFile',str(output)],cwd=ROOT/'06_FRONTEND',env=env,check=True)
        result=json.loads(output.read_text(encoding='utf-8'))
        if result['numPassedTests']!=1 or result['numFailedTests'] or not result['success']:raise RuntimeError('Real client workflow did not pass')
        evidence['workflowTests']=result['numPassedTests']
        browser_env=os.environ.copy()
        browser_env.update(NODE_EXTRA_CA_CERTS=str(pem), ERP_BROWSER_UI=dev.API, ERP_CLIENT_TEST_API=api)
        user=cfg['users']['Operator']
        subprocess.run(['node',str(ROOT/'06_FRONTEND/tests/browser-sales.mjs')],env=browser_env,
                       input=json.dumps({'username':user['username'],'password':user['password']}),
                       text=True,check=True,timeout=150)
        evidence['browserSaleWorkflow']=True
        for process in reversed(processes):
            if process.poll() is None:process.terminate()
            process.wait(timeout=20)
        evidence['isolatedProcessesStoppedBeforeIntegrity']=True
        evidence['integrityCounts']=backup.inspect(database);passed=True
    finally:
        for process in reversed(processes):
            if process.poll() is None:process.terminate()
            process.wait(timeout=20)
        if created:
            sql('master','-Q',f'IF DB_ID(N\'{database}\') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END')
            with closing(pyodbc.connect(dev.ODBC.replace('Database='+dev.DB+';','Database=master;'),autocommit=True)) as c:evidence['databaseRemoved']=c.execute('SELECT DB_ID(?)',database).fetchone()[0] is None
        _,after=backup.snapshot(dev.DB,columns)
        evidence.update(permanentDatabaseUnchanged=before==after,stableServicesUnchanged=all(dev.process_stamp(p['pid'])==p['stamp'] for p in entries),finishedAtUtc=datetime.now(timezone.utc).isoformat())
        evidence['passed']=passed and evidence['databaseRemoved'] and evidence['permanentDatabaseUnchanged'] and evidence['stableServicesUnchanged']
        (logs/'api-client-live.json').write_text(json.dumps(evidence,indent=2),encoding='utf-8')
    if not evidence['passed']:raise RuntimeError('Client workflow or environment preservation failed')
    print('SUCCESS: real typed-client OIDC/SQL/Python workflow; temporary DB removed; permanent DB unchanged')
if __name__=='__main__':main()


