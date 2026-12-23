import struct
data=open('UnityMCP/Assets/TitleScreen/Art/MenuSerif.ttf','rb').read()
def h(i):return struct.unpack_from('>H',data,i)[0]
def I(i):return struct.unpack_from('>I',data,i)[0]
cmap=next(I(p+8) for p in range(12,12+h(4)*16,16) if data[p:p+4]==b'cmap')
for i in range(h(cmap+2)):
    a=cmap+I(cmap+8+8*i); print('format',h(a))
    if h(a)!=4: continue
    n=h(a+6)//2
    def has(code):
        for j in range(n):
            e=a+14+2*j
            if h(e+2*n+2)<=code<=h(e):
                delta=h(e+4*n+2); r=e+6*n+2
                if h(r)==0:return (code+delta)%65536
                return h(r+h(r)+2*(code-h(e+2*n+2)))
        return 0
    print('missing', ''.join(c for c in '動作圓盤前空翻後空翻街舞排腿排腿霹靂舞大風車湯瑪斯迴旋伏地挺身太空漫步行走選擇取消確認返回方向鍵左鍵滑鼠點擊執行移動按下停止播放中跳躍跑步快速右鍵地圖背包尚無物品衝刺沿途位置家豪現在區域座標空間起點距離公尺行旅羅盤原點路徑WNSXZBM0123+-Space' if not has(ord(c))))

