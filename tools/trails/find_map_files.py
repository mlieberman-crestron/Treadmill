import re, sys, json, concurrent.futures as cf
import fsspec, pyarrow.parquet as pq
keys = re.findall(r'<Key>([^<]*)</Key>', open('/tmp/geo/list.xml').read())
W,E,S,N = -159.605,-159.575,22.200,22.226
fs = fsspec.filesystem('https', client_kwargs={'trust_env': True})
def stats(rg, name):
    for i in range(rg.num_columns):
        c = rg.column(i)
        if c.path_in_schema == name: return c.statistics.min, c.statistics.max
def check(k):
    url = 'https://overturemaps-us-west-2.s3.amazonaws.com/' + k
    try:
        with fs.open(url, block_size=4*1024*1024, cache_type='readahead') as f:
            pf = pq.ParquetFile(f)
            md = pf.metadata
            hits = []
            for r in range(md.num_row_groups):
                rg = md.row_group(r)
                x0,_ = stats(rg,'bbox.xmin'); _,x1 = stats(rg,'bbox.xmax')
                y0,_ = stats(rg,'bbox.ymin'); _,y1 = stats(rg,'bbox.ymax')
                if x0 <= E and x1 >= W and y0 <= N and y1 >= S: hits.append(r)
            return k, hits, md.num_row_groups
    except Exception as e:
        return k, 'ERR ' + repr(e)[:200], 0
with cf.ThreadPoolExecutor(12) as ex:
    res = list(ex.map(check, keys))
json.dump(res, open('/tmp/geo/hits.json','w'))
for k,h,n in res:
    if h: print(k[-60:], h if isinstance(h,str) else (len(h), n))
