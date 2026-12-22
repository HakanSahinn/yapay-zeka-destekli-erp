import argparse
import json
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]

def ts(schema):
    if '$ref' in schema:value='Schemas['+json.dumps(schema['$ref'].split('/')[-1])+']'
    elif 'enum' in schema:
        if not schema['enum']:raise ValueError('OpenAPI enum must contain at least one value')
        value=' | '.join(json.dumps(v,ensure_ascii=False) for v in schema['enum'])
    elif 'oneOf' in schema or 'anyOf' in schema:value=' | '.join('('+ts(s)+')' for s in schema.get('oneOf',schema.get('anyOf',[])))
    elif 'allOf' in schema:value=' & '.join('('+ts(s)+')' for s in schema['allOf'])
    elif schema.get('type')=='array':value='Array<'+ts(schema['items'])+'>'
    elif schema.get('type')=='object':
        required=schema.get('required',[])
        fields=[json.dumps(k)+('' if k in required else '?')+': '+ts(v) for k,v in schema.get('properties',{}).items()]
        extra=schema.get('additionalProperties')
        if extra:fields.append('[key: string]: '+(ts(extra) if isinstance(extra,dict) else 'unknown'))
        value='{ '+('; '.join(fields))+' }'
    elif schema.get('type') in ('integer','number'):value='number'
    elif schema.get('type')=='boolean':value='boolean'
    elif schema.get('type')=='string':value='string'
    else:raise ValueError('Unsupported schema '+str(schema))
    return value+' | null' if schema.get('nullable') else value

def generate(document):
    lines=['export type Schemas = {']
    for name,schema in document['components']['schemas'].items():lines.append('  '+json.dumps(name)+': '+ts(schema)+';')
    lines+=['};','export const operations = {'];arguments=[];responses=[];ids=set()
    for path,methods in document['paths'].items():
        for method,operation in methods.items():
            name=operation['operationId']
            if name in ids:raise ValueError('Duplicate operation ID')
            ids.add(name);params=operation.get('parameters',[])
            descriptor={'path':path,'method':method.upper(),'authenticated':bool(operation.get('security',document.get('security',[]))),'query':[p['name'] for p in params if p['in']=='query'],'roles':operation.get('x-required-roles',[])}
            lines.append('  '+json.dumps(name)+': '+json.dumps(descriptor,ensure_ascii=False)+',')
            fields=[]
            for location in ('path','query'):
                group=[p for p in params if p['in']==location]
                if group:
                    fields.append(location+('' if any(p.get('required') for p in group) else '?')+': { '+'; '.join(json.dumps(p['name'])+('' if p.get('required') else '?')+': '+ts(p['schema']) for p in group)+' }')
            body=operation.get('requestBody')
            if body:fields.append('body'+('' if body.get('required') else '?')+': '+ts(body['content']['application/json']['schema']))
            arguments.append('  '+json.dumps(name)+': { '+'; '.join(fields)+' };')
            response=operation['responses']['200']['content']['application/json']['schema']
            responses.append('  '+json.dumps(name)+': '+ts(response)+';')
    lines+=['} as const;','export type OperationId = keyof typeof operations;','export type OperationArguments = {',*arguments,'};','export type OperationResponses = {',*responses,'};','']
    return '\n'.join(lines)

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--root',type=Path,default=ROOT);parser.add_argument('--output',type=Path);parser.add_argument('--check',action='store_true');args=parser.parse_args()
    document=json.loads((args.root/'01_DOKUMANTASYON/OpenApi.v1.json').read_text(encoding='utf-8'))
    output=args.output or args.root/'06_FRONTEND/src/generated/api-contract.ts';text=generate(document)
    if args.check:
        if not output.is_file() or output.read_text(encoding='utf-8')!=text:raise RuntimeError('API client is stale; run generate_api_client.py and commit the output')
        print('API client matches current OpenAPI')
    else:
        output.parent.mkdir(parents=True,exist_ok=True);output.write_text(text,encoding='utf-8');print('Generated API contract: '+str(output))
if __name__=='__main__':main()
