#!/usr/bin/env python3
"""Independent verification of the specific frozen acquisition; no network.
Writes source fact/observation inventory for C# rendered-page and geometry assertions.
Usage: python verify_snapshot.py SNAPSHOT EXPECTED_JSON [PDF_DIRECTORY]
PDF_DIRECTORY contains public-microsoft/public-microsoft.txt and public-economy/public-economy.txt
from pdftotext -layout. These are independent checks, not a second report generator.
"""
import sys, json, hashlib, pathlib, re
from decimal import Decimal, ROUND_HALF_UP
from datetime import datetime
from collections import defaultdict
p, out = map(pathlib.Path, sys.argv[1:3])
manifest=json.loads((p/'provenance.json').read_bytes())
urls={'SEC-MS':'https://data.sec.gov/api/xbrl/companyfacts/CIK0000789019.json','WB-GDP':'https://api.worldbank.org/v2/country/US/indicator/NY.GDP.MKTP.CD?format=json&per_page=100','TREASURY':'https://api.fiscaldata.treasury.gov/services/api/fiscal_service/v2/accounting/od/avg_interest_rates?sort=-record_date&page%5Bsize%5D=100'}
assert manifest['version']==1 and {r['id'] for r in manifest['sources']}==set(urls) and len(manifest['sources'])==3
sources={}; meta={}
for r in manifest['sources']:
    assert r['url']==r['finalUrl']==urls[r['id']] and r['httpStatus']==200 and r['status']=='DOWNLOADED'
    t=datetime.fromisoformat(r['retrievedUtc']); assert t.utcoffset().total_seconds()==0
    raw=(p/r['file']).read_bytes(); assert len(raw)==r['bytes'] and hashlib.sha256(raw).hexdigest()==r['sha256']
    sources[r['id']]=json.loads(raw,parse_float=Decimal);meta[r['id']]=r
    print('PASS',r['id'],'HTTP 200 recorded; exact URL, UTC, bytes, SHA-256',r['sha256'])
sec=sources['SEC-MS']; assert int(sec['cik'])==789019 and sec['entityName']=='MICROSOFT CORP'
tags={'Revenue':'RevenueFromContractWithCustomerExcludingAssessedTax','Net income':'NetIncomeLoss','Total assets':'Assets','Total liabilities':'Liabilities','Operating cash flow':'NetCashProvidedByUsedInOperatingActivities','Investing cash flow':'NetCashProvidedByUsedInInvestingActivities','Financing cash flow':'NetCashProvidedByUsedInFinancingActivities'}
instant={'Total assets','Total liabilities'}; cutoff=meta['SEC-MS']['retrievedUtc'][:10]
# This snapshot has these actual five latest completed fiscal years. Assert that independently.
years=range(2022,2027); records=[]; selected={}
for year in years:
    end=f'{year}-06-30'; start=f'{year-1}-07-01'; selected[str(year)]={}
    for label,tag in tags.items():
        candidates=[r for r in sec['facts']['us-gaap'][tag]['units']['USD'] if r.get('form')=='10-K' and r.get('end')==end and r.get('start')==(None if label in instant else start) and end<=r['filed']<=cutoff]
        assert candidates,(year,label)
        latest=max(r['filed'] for r in candidates); group=[r for r in candidates if r['filed']==latest]; assert len({r['val'] for r in group})==1
        r=max(group,key=lambda r:r['accn']); selected[str(year)][label]=str(r['val']);records.append({'year':year,'label':label,'tag':tag,'unit':'USD',**r})
assert not any(r.get('form')=='10-K' and r.get('end','')>'2026-06-30' and r.get('filed','')<=cutoff for r in sec['facts']['us-gaap'][tags['Revenue']]['units']['USD'])
wb=sources['WB-GDP']; assert wb[0]['page']==wb[0]['pages']==1 and len(wb[1])==wb[0]['total']==66
assert all(r['indicator']['id']=='NY.GDP.MKTP.CD' and r['countryiso3code']=='USA' for r in wb[1]); assert len({r['date'] for r in wb[1]})==66
valid=[r for r in wb[1] if r['value'] is not None]; gdp=sorted(valid,key=lambda r:r['date'])[-10:]; assert [r['date'] for r in gdp]==[str(x) for x in range(2016,2026)]
tr=sources['TREASURY']; assert len(tr['data'])==tr['meta']['count']==100; assert [r['record_date'] for r in tr['data']]==sorted([r['record_date'] for r in tr['data']],reverse=True)
rate_rows={k:[] for k in ('Treasury Bills','Treasury Bonds','Treasury Notes')}
for r in tr['data']:
    if r['security_desc'] in rate_rows:
        assert r['security_type_desc']=='Marketable'; rate_rows[r['security_desc']].append(r)
for key,v in rate_rows.items():
    v.sort(key=lambda r:r['record_date']); assert len(v)==7 and len({r['record_date'][:7] for r in v})==7
fmt=lambda x,div=1:f"{(Decimal(x)/Decimal(div)).quantize(Decimal('0.01'),rounding=ROUND_HALF_UP):,.2f}"
if len(sys.argv)>3:
    pdfdir=pathlib.Path(sys.argv[3]); ms=(pdfdir/'public-microsoft/public-microsoft.txt').read_text().split('\f'); ec=(pdfdir/'public-economy/public-economy.txt').read_text().split('\f')
    assert len([x for x in ms if x.strip()])==6 and len([x for x in ec if x.strip()])==4
    for r in records:
        page=ms[2027-r['year']]; assert re.search(r'^\s*'+re.escape(r['label'])+r'\s+'+re.escape(fmt(r['val'],10**9))+r'\s*$',page,re.M),(r['year'],r['label']); assert f"us-gaap:{r['tag']} | USD" in page and f"filed {r['filed']} | accession {r['accn']}" in page
    for r in gdp: assert re.search(r'^\s*'+r['date']+r'\s+'+re.escape(fmt(r['value'],10**12))+r'\s*$',ec[0],re.M),r['date']
    for i,(key,rows) in enumerate(rate_rows.items(),1):
        page=ec[i]; assert key in page and 'not spot market yields' in page
        for r in rows: assert re.search(r'^\s*'+r['record_date'][:7]+r'\s+'+re.escape(fmt(r['avg_interest_rate_amt']))+r'\s*$',page,re.M),(key,r['record_date'])
    assert fmt((Decimal(selected['2026']['Revenue'])/Decimal(selected['2025']['Revenue'])-1)*100)+'%' in ms[0]
    assert fmt((Decimal(gdp[-1]['value'])/Decimal(gdp[-2]['value'])-1)*100)+'%' in ec[0]
    for i,rows in enumerate(rate_rows.values(),1): assert fmt(Decimal(rows[-1]['avg_interest_rate_amt'])-Decimal(rows[-2]['avg_interest_rate_amt']))+' percentage points' in ec[i]
    print('PASS 35 SEC table values and filing references; 10 GDP rows; 21 Treasury rows; five KPI comparisons in extracted PDF text')
expected={'microsoft':selected,'secRecords':records,'gdp':[{ 'period':r['date'],'value':str(r['value'])} for r in gdp],'rates':{k:[{'period':r['record_date'][:7],'value':r['avg_interest_rate_amt']} for r in rows] for k,rows in rate_rows.items()}}
out.write_text(json.dumps(expected,indent=2,default=str)+'\n')
print('PASS independent selection: 35 SEC facts, 10 GDP observations, 21 Treasury observations')
