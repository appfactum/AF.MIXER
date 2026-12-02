# Interaktive Bedienelemente in XAML ohne Hilfeschlüssel melden (eigener Key, Key über Style-Setter, Key am Template-Eltern).
import re, sys, glob, os
from lxml import etree
INTERACTIVE = {'Button','ToggleButton','RadioButton','CheckBox','Slider','TextBox','ComboBox','ListBox','ListView','PasswordBox','RepeatButton','Hyperlink','MenuItem','TabItem','Expander','DataGrid','TreeView'}
NONINTERACTIVE_CUSTOM = {'MasonryPanel','FreeLayoutHost','FractionPanel','ChromeWindow','FaderScale','RecordingIconView','RecordingChip','RecordingMeterBar','ModuleVisualView','WavetableDisplay','SpectrumBarsView','OverlapSpectrumView','EffectDisplayView','ProjectPreviewDisplay','ClipSummaryLane'}
root=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','src','AF.Mixer.App')
files=[f for f in sorted(glob.glob(root+'/**/*.xaml', recursive=True)) if '/obj/' not in f and '/bin/' not in f]
X='{http://schemas.microsoft.com/winfx/2006/xaml}'
keyed_styles=set()
trees={}
for f in files:
    try: trees[f]=etree.parse(f)
    except Exception as e: print('PARSE',f,e)
changed=True
styles={}
for f,t in trees.items():
    for st in t.iter():
        if isinstance(st.tag,str) and st.tag.endswith('}Style') and st.get(X+'Key'):
            styles[st.get(X+'Key')]=st
def style_has_key(name, seen=()):
    st=styles.get(name)
    if st is None or name in seen: return False
    for s in st.iter():
        if isinstance(s.tag,str) and s.tag.endswith('}Setter') and 'ContextHelp.Key' in (s.get('Property') or ''): return True
    b=st.get('BasedOn') or ''
    m=re.search(r'StaticResource\s+([^}\s]+)',b)
    return bool(m) and style_has_key(m.group(1), seen+(name,))
total=0; missing=[]
for f,tree in trees.items():
    for el in tree.iter():
        if not isinstance(el.tag,str): continue
        ns,_,local=el.tag.rpartition('}')
        if '.' in local: continue
        anc=[a for a in el.iterancestors() if isinstance(a.tag,str)]
        if any(a.tag.endswith('}ControlTemplate') or a.tag.endswith('}Style') for a in anc): continue
        custom = 'AF.Mixer.App.Controls' in ns
        if local not in INTERACTIVE and not custom: continue
        if custom and local in NONINTERACTIVE_CUSTOM: continue
        if local=='ComboBox' and False: pass
        has = any(k.endswith('ContextHelp.Key') for k in el.attrib)
        if not has:
            m=re.search(r'StaticResource\s+([^}\s]+)', el.get('Style') or '')
            if m and style_has_key(m.group(1)): has=True
        total+=1
        if not has:
            grp = any(any(k.endswith('ContextHelp.Key') for k in a.attrib) for a in anc)
            own = any(k.endswith('ContextHelp.Description') for k in el.attrib)
            if own: continue
            missing.append((os.path.relpath(f,root), el.sourceline, local + ('' if not grp else ' (Gruppe)')))
print('interactive', total, 'missing', len(missing))
if len(sys.argv)>1:
    for m in missing: print('%s:%d %s'%m)
