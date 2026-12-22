"""Offline forecast accuracy and sales distribution monitoring. Never writes SQL."""
import argparse
import csv
from datetime import date, datetime
import hashlib
import json
import math
from pathlib import Path
from uuid import UUID
import business_day
from evaluate_history import load_history
from Demand_Forecasting import metrics

def monitor(history_path,predictions_path,tenant,as_of,source,wape_limit=.30,drift_ratio=2.0):
    if source not in ('real','synthetic') or not 0<wape_limit<=10 or not 1<drift_ratio<=100:raise ValueError('Invalid monitoring configuration')
    histories=load_history(history_path,tenant,as_of);tenant=UUID(str(tenant));predictions={}
    with Path(predictions_path).open(encoding='utf-8-sig',newline='') as stream:
        reader=csv.DictReader(stream)
        if reader.fieldnames!=['tenant_id','product_id','issued_at','date','quantity']:raise ValueError('Expected tenant_id,product_id,issued_at,date,quantity')
        for line,row in enumerate(reader,2):
            if line>100001:raise ValueError('Prediction file exceeds 100000 rows')
            try:
                if None in row or any(v is None for v in row.values()):raise ValueError('Malformed columns')
                if UUID(row['tenant_id'])!=tenant:raise ValueError('Unauthorized tenant')
                product=str(UUID(row['product_id']));day=date.fromisoformat(row['date']);issued=datetime.fromisoformat(row['issued_at'].replace('Z','+00:00'))
                value=float(row['quantity'])
                if issued.tzinfo is None or business_day.today(issued)>=day:raise ValueError('Forecast must be issued before its target business day')
                if day>=as_of or product not in histories or day not in histories[product].index:raise ValueError('Completed observed target day required')
                if not math.isfinite(value) or value<0:raise ValueError('Prediction must be finite and nonnegative')
                if day in predictions.setdefault(product,{}):raise ValueError('Duplicate product/day forecast; select one horizon before monitoring')
                predictions[product][day]=value
            except (ValueError,TypeError):raise ValueError(f'Invalid prediction row {line}') from None
    if not predictions:raise ValueError('No completed predictions')
    products={}
    for product,values in sorted(predictions.items()):
        days=sorted(values);history=histories[product];actual=[float(history[d]) for d in days]
        m=metrics(actual,[values[d] for d in days]);recent=float(history.iloc[-7:].mean());prior=float(history.iloc[-35:-7].mean())
        ratio=recent/prior if prior>0 else None
        drift=(prior==0 and recent>0) or (ratio is not None and (ratio>drift_ratio or ratio<1/drift_ratio))
        products[product]={'matched_days':len(days),'first_day':days[0].isoformat(),'last_day':days[-1].isoformat(),'metrics':m,'recent7_mean':recent,'prior28_mean':prior,'sales_mean_ratio':ratio,'alerts':(["accuracy_wape"] if m['wape_percent'] is not None and m['wape_percent']/100>wape_limit else [])+(["sales_distribution_shift"] if drift else [])}
    return {'schema_version':1,'source':source,'tenant_id':str(tenant),'as_of_exclusive':as_of.isoformat(),'history_sha256':hashlib.sha256(Path(history_path).read_bytes()).hexdigest(),'predictions_sha256':hashlib.sha256(Path(predictions_path).read_bytes()).hexdigest(),'wape_limit':wape_limit,'drift_ratio':drift_ratio,'products':products,'limitations':['Source label is declared by operator, not verified.','Observed sales are not unconstrained demand.','Alerts are review signals, not automatic model or stock changes.','Only days with provided forecasts are scored; matched_days reports coverage.']}
def main():
    p=argparse.ArgumentParser(description=__doc__)
    for key in ('history','predictions','output'):p.add_argument('--'+key,type=Path,required=True)
    p.add_argument('--tenant',type=UUID,required=True);p.add_argument('--as-of',type=date.fromisoformat,required=True);p.add_argument('--source',choices=['real','synthetic'],required=True)
    p.add_argument('--wape-limit',type=float,default=.30);p.add_argument('--drift-ratio',type=float,default=2.0);a=p.parse_args()
    if a.output.exists() or a.output.resolve() in (a.history.resolve(),a.predictions.resolve()):p.error('Output must be a new file')
    report=monitor(a.history,a.predictions,a.tenant,a.as_of,a.source,a.wape_limit,a.drift_ratio)
    a.output.parent.mkdir(parents=True,exist_ok=True)
    with a.output.open('x',encoding='utf-8') as f:json.dump(report,f,indent=2,allow_nan=False)
    print('Offline monitoring completed: '+str(a.output))
if __name__=='__main__':main()
