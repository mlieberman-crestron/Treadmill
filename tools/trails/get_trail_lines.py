import json, fsspec, pyarrow.parquet as pq, pyarrow.compute as pc, struct
res = json.load(open('/tmp/geo/hits.json'))
W,E,S,N = -159.605,-159.575,22.200,22.226
fs = fsspec.filesystem('https', client_kwargs={'trust_env': True})
out = []
for k,h,n in res:
    if not h or isinstance(h,str): continue
    with fs.open('https://overturemaps-us-west-2.s3.amazonaws.com/'+k, block_size=8*1024*1024, cache_type='readahead') as f:
        pf = pq.ParquetFile(f)
        print(pf.schema_arrow.names)
        for r in h:
            t = pf.read_row_group(r, columns=['id','geometry','bbox','subtype','class','names','sources'])
            b = t['bbox'].combine_chunks()
            m = pc.and_(pc.and_(pc.less_equal(b.field('xmin'),E), pc.greater_equal(b.field('xmax'),W)), pc.and_(pc.less_equal(b.field('ymin'),N), pc.greater_equal(b.field('ymax'),S)))
            t = t.filter(m)
            for row in t.to_pylist():
                g = row['geometry']
                # WKB linestring
                bo = '<' if g[0]==1 else '>'
                typ, = struct.unpack(bo+'I', g[1:5])
                if typ != 2: continue
                cnt, = struct.unpack(bo+'I', g[5:9])
                pts = [struct.unpack(bo+'dd', g[9+16*i:25+16*i]) for i in range(cnt)]
                nm = (row['names'] or {}).get('primary')
                out.append({'id':row['id'],'class':row['class'],'subtype':row['subtype'],'name':nm,'pts':pts,'src':[s.get('dataset') for s in (row['sources'] or [])]})
json.dump(out, open('/tmp/geo/segs.json','w'))
for o in out: print(o['class'], o['name'], len(o['pts']), o['pts'][0], o['pts'][-1], o['src'])
