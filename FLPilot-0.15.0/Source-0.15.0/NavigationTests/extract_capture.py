"""Offline, no sockets. Extract only the four gameplay RPCs used by the supplied two loopback recordings."""
import collections, gzip, pathlib, struct, sys, zlib

def datagrams(path):
    with (gzip.open if str(path).lower().endswith('.gz') else open)(path,'rb') as inp:
        i = 0
        while header := inp.read(8):
            kind,size = struct.unpack('<II',header)
            if size < 12 or size > 16777216: raise ValueError("pcapng block size")
            block = inp.read(size-8)
            if len(block)!=size-8 or struct.unpack('<I',block[-4:])[0]!=size: raise ValueError("truncated block")
            if kind!=6: continue
            i+=1
            iface,hi,lo,cap,_ = struct.unpack_from('<5I',block)
            if i==1: start=(hi<<32)+lo
            packet=block[20:20+cap]
            if len(packet)<32 or packet[:4]!=bytes.fromhex('02000000') or packet[4]>>4!=4 or packet[13]!=17:continue
            if packet[16:20]!=packet[20:24]: continue
            pos=4+4*(packet[4]&15)
            src,dst,length,_=struct.unpack_from('>4H',packet,pos)
            if 2302 not in (src,dst) or pos+length>len(packet):continue
            yield i,((hi<<32)+lo-start)/1e9,src,dst,packet[pos+8:pos+length]

def split(payload):
    if payload[:2]==b'\x3f\0':
        yield payload[4:]
    elif payload[:2]==b'\x3f\x04':
        i=4
        lengths=[]
        while True:
            low,flags=payload[i:i+2]
            i+=2
            lengths.append(low+((flags>>3)<<8))
            if flags&1:break
        i=(i+3)&~3
        for length in lengths:
            if i+length>len(payload):raise ValueError("bad DPlay batch")
            yield payload[i:i+length]
            i=(i+length+3)&~3

def extract(path,idx,output):
    counts=collections.Counter()
    for n,t,src,dst,data in datagrams(path):
        for original in split(data):
            raw=zlib.decompress(original) if original[:1]==b'x' else original
            op=raw[:2].hex()
            if dst==2302 and src==2307 and op in ('2003','0303','0201'):
                peer='P'
            elif src==2302 and op=='2802':
                peer={2307:'P',2303:'A',2304:'B'}[dst]
            else:continue
            counts[op,peer]+=1
            print(idx,n,f"{t:.7f}",peer,original.hex(),sep='\t',file=output)
    print(path.name,dict(counts))

if __name__=='__main__':
    if len(sys.argv)!=4:sys.exit('python extract_capture.py single.pcapng group.pcapng.gz output.tsv')
    with open(sys.argv[3],'w',encoding='ascii',newline='\n') as out:
        for idx,name in enumerate(sys.argv[1:3]):extract(pathlib.Path(name),idx,out)
