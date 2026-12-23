from pathlib import Path
d=Path('UnityMCP/Assets/GameScreen')
p=d/'Resources/Journey/Footlight.shader'
s=p.read_text(encoding='utf8')
s=s.replace('float2 p = f.uv;', 'float2 p = f.uv * float2(1.0, 4.0);')
s=s.replace('float trail = 1.0-smoothstep(0,.016,abs(frac((p.y+_Travel)*3.0)-.5));','''// Two lines of markers fixed to the stage, not to the moving player.
                float z = (p.y + _Travel)*1.375;
                float along = abs(frac(z*2.0+.5)-.5)*.5;
                float major = 1.0 - step(.25,abs(frac(z*.5+.5)-.5)*2);
                float side = abs(abs(p.x)-.62);
                float dist = side/(.028+.038*major) + along/(.052+.064*major);
                float mark = (1.0-smoothstep(.45,1.3,dist)) * (1.0-smoothstep(.85,3.45,abs(p.y))) * _Motion;''')
s=s.replace('                float tick = (1.0-smoothstep(.0,.028,abs(abs(p.x)-.36)))*trail;', '')
s=s.replace('float3(.13,.53,.45)*tick*glow*_Motion;', 'lerp(float3(.07,.27,.24),float3(.38,.25,.10),major)*mark;')
p.write_text(s,encoding='utf8')
p=d/'AdventurePlayer.cs'
s=p.read_text(encoding='utf8').replace('    float followZ, followVelocity;', '    float followZ, followVelocity, marks, motionTail, lastZ;')
s=s.replace('lightPool.localScale = Vector3.one * 2.75f;', 'lightPool.localScale = new Vector3(2.75f,11f,1f);')
s=s.replace('        poolMaterial.SetFloat("_Motion",speed/sprintSpeed);','''        if (Mathf.Abs(p.z-lastZ) > .00001f) motionTail=.55f;
        lastZ=p.z;
        motionTail=Mathf.Max(0,motionTail-Time.deltaTime);
        marks=Mathf.MoveTowards(marks,motionTail>0 ? 1f : 0f,Time.deltaTime*(motionTail>0 ? 4f : 1.6f));
        poolMaterial.SetFloat("_Motion",marks);''')
s=s.replace('Mathf.Repeat(p.z,2.75f)/1.375f','Mathf.Repeat(p.z,2f)/1.375f')
s=s.replace('        bool escape = keys?.escapeKey.wasPressedThisFrame == true;', '''        bool escape = keys?.escapeKey.wasPressedThisFrame == true;
        bool startRun = keys?.wKey.wasPressedThisFrame == true || hud.RunHeld || hud.SprintHeld;''').replace('(pending >= 0 || jog || jump || (escape', '(pending >= 0 || startRun || jump || (escape')
s=s.replace('        if (!flying) distance = Mathf.Repeat(distance+transform.position.z-before,StrideLength);', '        if (!flying) distance = Mathf.Repeat(distance+(transform.position.z-before),StrideLength);')
s=s.replace('        float enter = low ? .34f : index == Back ? .17f : .1f;', '        float enter = low ? .34f : index == Back ? .17f : .1f;')
p.write_text(s,encoding='utf8')

