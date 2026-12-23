from pathlib import Path
folder=Path('UnityMCP/Assets/GameScreen')
src=folder/'AdventurePlayer.cs'
s=src.read_text(encoding='utf-8-sig')
s=s[:s.index('        // Keep the imported')]+'''        // The baked takes face +Z once sampled. The FBX importer's preview pose is rotated.
'''+s[s.index('        var shader'):];src.write_text(s.rstrip()+'\n',encoding='utf-8')
src=folder/'AdventureHudSymbol.cs'
s=src.read_text(encoding='utf-8-sig').replace('public sealed class AdventureHudSymbol','[RequireComponent(typeof(CanvasRenderer))]\npublic sealed class AdventureHudSymbol').replace('            case Shape.Grid:', '            case Shape.Grid:').replace('        {\n\n\n            case','        {\n            case')
s=s.replace('i == 4 ? .005f : .002f','i == 4 ? .006f : .0032f')
src.write_text(s,encoding='utf8')
src=folder/'AdventureHud.cs'
s=src.read_text(encoding='utf8')
s=s.replace('private RectTransform[] motion', 'private readonly RectTransform[] motion').replace('private Image[] highlights','private readonly Image[] highlights').replace('private RectTransform[] shortcuts','private readonly RectTransform[] shortcuts')
s=s.replace('        Frame(frame, Ink);','''        Frame(frame, Ink);
        for (int x=-1; x<=1; x+=2)
        for (int y=-1; y<=1; y+=2)
        {
            Rule(frame,"Trim",x*178,y*171,26,1,Gold);
            Rule(frame,"Trim",x*191,y*158,1,26,Gold);
            var tip=Box("Corner",frame,Center,x*191,y*171,5,5);
            tip.localRotation=Quaternion.Euler(0,0,45);
            tip.gameObject.AddComponent<Image>().color=Gold;
        }''')
s=s.replace('Label(map, "地圖", -135, 145, 80, 40, 27, Cream);','''Art(map,"Dial",-151,145,42);
        Label(map, "地圖", -91, 145, 80, 40, 25, Cream);''')
s=s.replace('Label(bag, "背包", -135, 145, 80, 40, 27, Cream);','''Art(bag,"Satchel",-151,145,42);
        Label(bag, "背包", -91, 145, 80, 40, 25, Cream);
        Label(bag, "0 / 15", 92, 144, 94, 32, 16, Gold);''')
s=s.replace('        Icon(close, AdventureHudSymbol.Shape.Close, 0, 0, 19, Cream);','        Icon(close, AdventureHudSymbol.Shape.Close, 0, 0, 24, Cream);')
s=s.replace('        Rule(grid, "Northbound trail", 0, 0, 2, 0, new Color32(105,211,182,255)); \n        trail = (RectTransform)grid.GetChild(0);','''        trail = Rule(grid, "Northbound trail", 0, 0, 2, 0, new Color32(105,211,182,255));
        Label(grid, "起點", 32, 0, 50, 26, 14, Quiet);''')
s=s.replace('private static void Rule(', 'private static RectTransform Rule(')
s=s.replace('        image.raycastTarget = false;\n    }\n\n    private static RectTransform Box','        image.raycastTarget = false;\n        return image.rectTransform;\n    }\n\n    private static RectTransform Box')
s=s.replace('Label(map, "N", 0, 102, 30, 16, 13, Gold);','''Label(map, "N", 0, 103, 30, 16, 13, Gold);
        Label(map, "S", 0, -116, 30, 16, 13, Gold);
        Label(map, "W", -114, -7, 24, 18, 13, Gold);
        Label(map, "E", 114, -7, 24, 18, 13, Gold);''')
s=s.replace('0, -139, 340, 32, 17','0, -145, 340, 32, 17')
s=s.replace('marker = Icon(grid, AdventureHudSymbol.Shape.Player, 0, 0, 20, Cream);','marker = Art(grid,"North",0,0,25).rectTransform;')
s=s.replace('var close = Box("Close", frame, Center, 164, 145','var close = Box("Close", frame, Center, 155, 145')
src.write_text(s,encoding='utf8')

