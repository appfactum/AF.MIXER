# Erzeugt LoopLibrary.Factory.cs: die mitgelieferten Loops als Daten (Kennung, Namen, Genre, Instrument, Preset, Muster).
OUT='/home/claude/afmixer/src/AF.Mixer.ViewModels/Loops/LoopLibrary.Factory.cs'
P='InstrumentKind.Pads'; M='InstrumentKind.MonoSynth'; K='InstrumentKind.Keys'; O='InstrumentKind.Organ'; Y='InstrumentKind.Poly'; W='InstrumentKind.Wavetable'; F='InstrumentKind.FmSynth'
L=[]
def q(s): return '"'+s.replace('\\','\\\\').replace('"','\\"')+'"'
def add(id,en,de,cat,genre,kind,preset,bars,gen,swing=50):
    L.append(f'        new({q(id)}, new({q(en)}, {q(de)}), LoopCategory.{cat}, {kind}, {q(preset)}, {bars}, (root, minor) => {gen}, LoopGenre.{genre}, {swing}),')
def drums(id,en,de,genre,kit,bars,lines,swing=50,cat='Drums',s8=0):
    grid=', '.join(f"('{v}', {q(p)})" for v,p in lines)
    g=f'Grid({bars}, [{grid}])'
    if s8: g=f'Swing8({g}, {s8})'
    add(id,en,de,cat,genre,P,kit,bars,g,swing)
def bass(id,en,de,genre,kind,preset,cells,prog,bars=4,base=36,swing=50,s8=0):
    g=f'Bass(root, minor, {bars}, {q(cells)}, {q(prog)}, {base})'
    if s8: g=f'Swing8({g}, {s8})'
    add(id,en,de,'Bass',genre,kind,preset,bars,g,swing)
def comp(id,en,de,cat,genre,kind,preset,cells,prog,bars=4,base=60,seventh=False,swing=50,s8=0):
    g=f'Comp(root, minor, {bars}, {q(cells)}, {q(prog)}, {base}, {"true" if seventh else "false"})'
    if s8: g=f'Swing8({g}, {s8})'
    add(id,en,de,cat,genre,kind,preset,bars,g,swing)
def arp(id,en,de,cat,genre,kind,preset,cells,order,prog,bars=4,base=60,seventh=False,gate=0.8,swing=50):
    add(id,en,de,cat,genre,kind,preset,bars,f'Arp(root, minor, {bars}, {q(cells)}, {q(order)}, {q(prog)}, {base}, {"true" if seventh else "false"}, {gate})',swing)
def pad(id,en,de,genre,kind,preset,prog,bars=4,base=60,seventh=False,half=False,top=False,cat='Pads'):
    add(id,en,de,cat,genre,kind,preset,bars,f'Pad(root, minor, {bars}, {q(prog)}, {base}, {"true" if seventh else "false"}, {"true" if half else "false"}, {"true" if top else "false"})')
def mel(id,en,de,cat,genre,kind,preset,tokens,bars,base=72,s8=0,swing=50):
    g=f'Melody(root, minor, {q(tokens)}, {base})'
    if s8: g=f'Swing8({g}, {s8})'
    add(id,en,de,cat,genre,kind,preset,bars,g,swing)

# ---------------- Schlagzeug (AF Pads) ----------------
drums('pads.rock-straight','Straight Rock','Gerader Rock','Rock','pads.acoustic-rock-room',2,[('K','X.......x.x.....|X.......x.x...x.'),('S','....X.......X...|....X.......X.xx'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x...'),('Y','X...............|................')])
drums('pads.rock-halftime','Heavy Half-Time','Schwerer Half-Time','Rock','pads.acoustic-rock-room',2,[('K','X.....x...x.....|X.....x..x.x....'),('S','........X.......|........X.....x.'),('D','x...x...x...x...|x...x...x...x...'),('Y','X...............|................')])
drums('pads.indie-drive','Indie Drive','Indie-Antrieb','Rock','pads.pop-indie',1,[('K','X..x..x.X..x..x.'),('S','....X.......X...'),('H','XxxxXxxxXxxxXxxx')])
drums('pads.pop-radio','Radio Pop','Radio-Pop','Pop','pads.pop-radio',1,[('K','X.....x.x.x.....'),('S','....X.......X...'),('H','x.x.x.x.x.x.x.x.'),('C','....x.......x...')])
drums('pads.pop-ballad','Slow Ballad','Langsame Ballade','Pop','pads.pop-ballad',2,[('K','X.........x.....|X.......x.x.....'),('R','....x.......x...|....x.......x...'),('H','x...x...x...x...|x...x...x...x.x.')])
drums('pads.pop-dance','Dance Pop','Dance-Pop','Pop','pads.pop-dance',1,[('K','X...X...X...X.x.'),('C','....X.......X...'),('H','..x...x...x...x.'),('A','o.ooo.ooo.ooo.oo')])
drums('pads.synthpop','Synth-Pop Beat','Synthpop-Beat','SynthPop','pads.pop-synth',2,[('K','X...x...X...x...|X...x...X...x...'),('S','....X.......X...|....X.......X...'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.'),('C','............x...|............x..x'),('T','................|..............x.'),('M','................|...............x')])
drums('pads.funk-ghost','Ghost Note Funk','Funk mit Ghost Notes','Funk','pads.acoustic-vintage-funk',2,[('K','X..x......x..x..|X..x...x..x.....'),('S','....X..o.o..X..o|....X..o.o..X.oo'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.'),('O','..........x.....|..............x.')],swing=54)
drums('pads.funk-pocket','Pocket Funk','Funk im Pocket','Funk','pads.pop-funk',1,[('K','X.....x..x.x....'),('S','....X..o....X..o'),('H','xxxxxxxxxxxxxxxx'),('O','......x.........')],swing=55)
drums('pads.disco','Disco Floor','Disco-Parkett','Disco','pads.house-disco',1,[('K','X...X...X...X...'),('S','....X.......X...'),('H','x...x...x...x...'),('O','..x...x...x...x.'),('C','....x.......x...')])
drums('pads.house-deep','Deep House','Deep House','House','pads.house-deep',1,[('K','X...X...X...X...'),('C','....X.......X...'),('H','..x...x...x...x.'),('A','o.ooo.ooo.ooo.oo')])
drums('pads.house-garage','2-Step Garage','2-Step Garage','House','pads.house-garage',2,[('K','X.........x.....|X......x..x.....'),('S','....X.......X...|....X.......X...'),('H','..x.x.x...x.x.x.|..x.x.x...x.x.xx'),('R','.......x........|...............x')],swing=58)
drums('pads.house-tech','Tech House','Tech House','House','pads.house-tech',1,[('K','X...X...X...X...'),('C','....X.......X...'),('H','..x...x...x...x.'),('R','...x......x....x'),('P','......x.......x.')])
drums('pads.house-chicago','Chicago Jack','Chicago Jack','House','pads.house-chicago',1,[('K','X...X...X...X...'),('C','....X.......X..x'),('H','x.x.x.x.x.x.x.x.'),('O','..x...x...x...x.'),('L','.............x..')])
drums('pads.techno-berlin','Berlin Techno','Berliner Techno','Techno','pads.techno-berlin',1,[('K','X...X...X...X...'),('H','..x...x...x...x.'),('A','oooooooooooooooo'),('C','....x.......x...'),('R','.......x.......x')])
drums('pads.techno-industrial','Industrial Stomp','Industrial-Stampfer','Techno','pads.techno-industrial',1,[('K','X..xX...X..xX.x.'),('S','....X.......X...'),('H','x.x.x.x.x.x.x.x.'),('L','..............xx')])
drums('pads.techno-minimal','Minimal Tick','Minimal-Ticken','Techno','pads.techno-minimal',1,[('K','X...X...X...X...'),('R','..x..x....x..x..'),('H','....x.......x...'),('P','x.....x.x.......')])
drums('pads.techno-acid','Acid Club','Acid-Club','Techno','pads.techno-acid-club',1,[('K','X...X...X...X...'),('C','....X.......X...'),('O','..x...x...x...x.'),('H','x.xxx.xxx.xxx.xx'),('T','...........x..x.')])
drums('pads.hiphop-boombap','Classic Boom Bap','Klassischer Boom Bap','HipHop','pads.hiphop-boom-bap',2,[('K','X......x..x.....|X.....x...x..x..'),('S','....X.......X...|....X.......X...'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.xo')],swing=60)
drums('pads.hiphop-lofi','Lo-Fi Study','Lo-Fi zum Lernen','LoFi','pads.hiphop-lofi-study',2,[('K','X.....x...x.....|X..x......x.....'),('R','....x.......x...|....x.......x..x'),('H','x.o.x.o.x.o.x.o.|x.o.x.o.x.o.x.oo')],swing=62)
drums('pads.hiphop-west','West Coast Bounce','Westküsten-Bounce','HipHop','pads.hiphop-west-coast',2,[('K','X..x....x.x.....|X..x....x.x..x..'),('C','....X.......X...|....X.......X...'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.'),('O','.......x........|.......x.......x')])
drums('pads.hiphop-jazz','Jazz Hop','Jazz-Hop','HipHop','pads.hiphop-jazz-hop',2,[('K','X.....x..x......|X......x..x.....'),('S','....X.......X..o|....X..o....X...'),('D','x..xx..xx..xx..x|x..xx..xx..xx..x')],swing=62)
drums('pads.trap-atlanta','Atlanta Trap','Atlanta Trap','Trap','pads.trap-atlanta',2,[('K','X.....x.....x...|X......x..x.....'),('C','........X.......|........X.......'),('H','x.x.x.x.xxx.x.x.|x.x.xxxxx.x.x.xx'),('O','.............x..|................')])
drums('pads.trap-drill','Drill Slide','Drill','Trap','pads.trap-drill',2,[('K','X.....x..x......|X.....x....x.x..'),('S','......X.......X.|......X.......X.'),('H','x..x..x.x..x..x.|x..x..x.x..xxxx.')])
drums('pads.trap-cloud','Cloud Trap','Cloud Trap','Trap','pads.trap-cloud',2,[('K','X.........x.....|X.......x.....x.'),('C','........X.......|........X.......'),('H','x...x.x.x...x.x.|x...x.x.x.xxx.x.'),('R','...x............|...x.......x....')])
drums('pads.dnb-roller','Drum & Bass Roller','Drum-&-Bass-Roller','DrumAndBass','pads.breaks-dnb',2,[('K','X.........x.....|X.........x..x..'),('S','....X.......X...|....X..o....X...'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.')])
drums('pads.jungle','Jungle Break','Jungle-Break','DrumAndBass','pads.breaks-jungle',2,[('K','X.....x...x.....|X..x......x.....'),('S','....X..x.x..X...|....X..x.x..X.xx'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.')])
drums('pads.breakbeat','Funky Breakbeat','Funkiger Breakbeat','Electro','pads.breaks-breakbeat',2,[('K','X.....x...X.....|X.....x..xX.....'),('S','....X..o....X..o|....X..o....X.x.'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.')])
drums('pads.electro-funk','Electro Funk','Electro-Funk','Electro','pads.breaks-electro-funk',1,[('K','X.....x...x.x...'),('S','....X.......X...'),('H','oooooooooooooooo'),('B','..x...x....x....')])
drums('pads.big-beat','Big Beat','Big Beat','Electro','pads.breaks-big-beat',2,[('K','X..x....X.x.....|X..x....X.x...x.'),('S','....X.......X...|....X.......X.X.'),('H','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.'),('Y','X...............|................')])
drums('pads.jazz-swing','Swing Ride','Swing auf dem Ride','Jazz','pads.acoustic-jazz',2,[('D','x...x.x.x...x.x.|x...x.x.x...x.x.'),('A','....x.......x...|....x.......x...'),('K','X.........o.....|x.......o.......'),('S','......o.....o...|...o......o...o.')],s8=0.16)
drums('pads.bossa','Bossa Nova','Bossa Nova','Latin','pads.acoustic-latin',2,[('K','X.....x.X.....x.|X.....x.X.....x.'),('R','x..x..x...x.x...|..x..x..x...x...'),('H','oooooooooooooooo|oooooooooooooooo')])
drums('pads.reggae-onedrop','One Drop','One Drop','Reggae','pads.acoustic-songwriter',2,[('K','........X.......|........X.......'),('R','........X.......|........X.....x.'),('H','x.xxx.xxx.xxx.xx|x.xxx.xxx.xxx.xx'),('O','..............x.|................')])
drums('pads.soul-motown','Motown Backbeat','Motown-Backbeat','Soul','pads.acoustic-vintage-funk',1,[('K','X.....x.x.......'),('S','....X...X...X...'),('H','x.x.x.x.x.x.x.x.'),('P','....x.......x...')])
drums('pads.folk-brush','Songwriter Shuffle','Songwriter-Shuffle','Folk','pads.acoustic-songwriter',2,[('K','X.......x.......|X.......x.x.....'),('R','....x.......x...|....x.......x...'),('A','x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.')],s8=0.12)
drums('pads.cinematic-pulse','Cinematic Pulse','Film-Puls','Cinematic','pads.fx-cinematic',2,[('K','X.....x.X.......|X.....x.X...x.x.'),('L','..x.....x.x.....|..x.....x.x..x..'),('Y','X...............|................')])

# ---------------- Percussion (AF Pads) ----------------
PC='Percussion'
drums('perc.son-clave','Son Clave & Congas','Son-Clave & Congas','Latin','pads.acoustic-latin',1,[('R','x..x..x...x.x...'),('B','o.o.o.o.o.o.o.o.'),('M','..x...xx..x...xx'),('L','......x.......x.')],cat=PC)
drums('perc.rumba-clave','Rumba Clave','Rumba-Clave','Latin','pads.acoustic-latin',1,[('R','x..x...x..x.x...'),('A','xoxoxoxoxoxoxoxo'),('M','....x.x.....x.xx')],cat=PC)
drums('perc.samba','Samba Batucada','Samba-Batucada','Latin','pads.acoustic-latin',1,[('A','XooxXooxXooxXoox'),('R','x.x..x.x.x..x.x.'),('L','....x.......X...'),('B','x.x.xx.x.x.xx.x.')],cat=PC)
drums('perc.afrobeat','Afrobeat Bells','Afrobeat-Glocken','Funk','pads.acoustic-vintage-funk',1,[('B','x.xx.x.xx.x.x.xx'),('A','oooooooooooooooo'),('M','..x..x....x..x..'),('R','....x.......x...')],cat=PC)
drums('perc.tribal-toms','Tribal Toms','Tribal-Toms','Techno','pads.techno-hypnotic',1,[('L','x..x..x.x..x..x.'),('M','..x.....x.x.....'),('T','......x.......x.')],cat=PC)
drums('perc.shaker-16','Shaker Sixteenths','Shaker in Sechzehnteln','Pop','pads.pop-funk',1,[('A','XoxoXoxoXoxoXoxo')],cat=PC)
drums('perc.tambourine','Offbeat Tambourine','Tamburin auf dem Offbeat','Soul','pads.acoustic-vintage-funk',1,[('P','..x...x...x...x.'),('A','o...o...o...o...')],cat=PC)
drums('perc.double-claps','Double Claps','Doppelte Claps','House','pads.house-chicago',2,[('C','....x.......x...|....x..x....x.x.')],cat=PC)
drums('perc.rim-shuffle','Rim Shuffle','Rim-Shuffle','HipHop','pads.hiphop-jazz-hop',1,[('R','..x..x....x..x.x'),('A','o.o.o.o.o.o.o.o.')],swing=62,cat=PC)
drums('perc.disco-cowbell','Disco Cowbell','Disco-Kuhglocke','Disco','pads.house-disco',1,[('B','x.x.x.x.x.x.x.x.'),('O','..x...x...x...x.')],cat=PC)
drums('perc.rock-toms','Tom Groove','Tom-Groove','Rock','pads.acoustic-rock-room',2,[('L','X..x..x.....x...|X..x..x.........'),('M','......x.x.......|......x.x...x.x.'),('T','.............xx.|..............xx')],cat=PC)
drums('perc.dnb-ride','Rolling Ride','Rollendes Ride','DrumAndBass','pads.breaks-dnb',1,[('D','x.xxx.xxx.xxx.xx'),('R','...x......x....x')],cat=PC)
drums('perc.trap-perc','Trap Percussion','Trap-Percussion','Trap','pads.trap-cloud',2,[('R','.......x..x.....|.......x..x..x..'),('P','x..x..x..x..x..x|x..x..x..x..x..x'),('O','..............x.|................')],cat=PC)
drums('perc.glitch','Glitch Clicks','Glitch-Klicks','Electro','pads.fx-glitch-box',2,[('R','x..x.x....x..x..|x.x..x...xx..x.x'),('P','..x...x.x......x|...x..x.....x...'),('T','.....x......x...|......x.......x.')],cat=PC)
drums('perc.reggae','Reggae Percussion','Reggae-Percussion','Reggae','pads.acoustic-songwriter',1,[('R','..x...x...x...x.'),('B','........x.......'),('A','o.o.o.o.o.o.o.o.')],cat=PC)
drums('perc.cinematic-toms','Epic Toms','Epische Toms','Cinematic','pads.fx-cinematic',2,[('L','X.....x.X.......|X.....x.X...x.x.'),('M','...........xx...|...........x.x..'),('T','................|..............xx')],cat=PC)
drums('perc.hats-open','Hi-Hat Drive','Hi-Hat-Antrieb','Pop','pads.pop-dance',1,[('H','xxxxxxxxxxxxxxxx'),('O','.......x.......x')],cat=PC)
drums('perc.jazz-ride','Ride & Foot Hat','Ride & Fuß-Hi-Hat','Jazz','pads.acoustic-jazz',1,[('D','x...x.x.x...x.x.'),('A','....x.......x...')],cat=PC,s8=0.16)
drums('perc.techno-hats','Peak-Time Hats','Peak-Time-Hats','Techno','pads.techno-peak-time',1,[('H','..x...x...x...x.'),('A','o.ooo.ooo.ooo.oo'),('Q','............x...')],cat=PC)
drums('perc.palmas','Hand Claps 3-3-2','Klatschen 3-3-2','Latin','pads.acoustic-latin',1,[('C','x..x..x.x..x..x.')],cat=PC)
drums('perc.lofi-dust','Lo-Fi Shaker','Lo-Fi-Shaker','LoFi','pads.hiphop-dusty-vinyl',1,[('A','o.x.o.x.o.x.o.x.'),('R','......x......x..')],swing=62,cat=PC)
drums('perc.afro-house','Afro House Toms','Afro-House-Toms','House','pads.house-deep',1,[('M','..x..x....x..x..'),('L','.......x.......x'),('A','xoxoxoxoxoxoxoxo'),('R','...x......x.....')],cat=PC)

# ---------------- Bass ----------------
bass('mono.bass-pop','Pop Root Notes','Pop-Grundtöne','Pop',M,'mono.warm-bass','R---r-..r---r-f-','pop')
bass('mono.bass-acid','Acid Line','Acid-Linie','Techno',M,'mono.acid-bass','r.rrorr.rror.rfo|r.rrorr.ofrr.rdo','vamp',bars=2)
bass('mono.bass-808','808 Slides','808-Slides','Trap',M,'mono.sine-sub','R-----..r-...r--|R-----....f--r--','sad',base=24+12)
bass('mono.bass-funk','Sixteenth Funk','Sechzehntel-Funk','Funk',M,'mono.funk-pulse','R..r.o..r..rt.f.|R..r.o.sr..r.fto','two',swing=55)
bass('mono.bass-disco','Disco Octaves','Disco-Oktaven','Disco',M,'mono.rubber-bass','r.o.r.o.r.o.rof.','fifties')
bass('mono.bass-reggae','Reggae Roots','Reggae-Roots','Reggae',M,'mono.round-bass','..r-r...r...f-r.|..r-r...t-f-....','reggae')
bass('mono.bass-reese','Rolling Reese','Rollender Reese','DrumAndBass',M,'mono.deep-reese','R-----------r-f-|R---------s---r-','sad')
bass('mono.bass-synthpop','Sequenced Sixteenths','Sechzehntel-Sequenz','SynthPop',M,'mono.pluck-bass','RrrrRrrrRrrrRrro','pop')
bass('mono.bass-rock','Driving Eighths','Treibende Achtel','Rock',M,'mono.ladder-bass','r.r.r.r.r.r.rfr.|r.r.r.r.r.r.t.f.','rock')
bass('mono.bass-hiphop','Laid-Back Hip-Hop','Entspannter Hip-Hop','HipHop',M,'mono.smooth-bass','R-....r...r-.d..|R-....r..t..f-..','sad',swing=58)
bass('mono.bass-house','Offbeat House','Offbeat-House','House',M,'mono.octave-duo-bass','..r...r...r...r.|..r...r...r..of.','house')
bass('mono.bass-wobble','Half-Time Wobble','Half-Time-Wobble','Electro',M,'mono.wobble-bass','R-------r---f---|R-------s---r-d-','vamp')
bass('wave.bass-reese','Neuro Roller','Neuro-Roller','DrumAndBass',W,'wave.reese-classic','R-------..r-r...|R-----..s-..f-r.','sad')
bass('wave.bass-808','Sub 808','Sub-808','Trap',W,'wave.808-wave','R---------..r-..|R------.....d-r-','pop',base=36)
bass('wave.bass-acid','Acid Wave','Acid-Welle','House',W,'wave.acid-wave','r..ro.r.r..rf.ro','house')
bass('wave.bass-electro','Electro 3-3-2','Electro 3-3-2','Electro',W,'wave.fm-bass','R..r..r.R..r..o.','two')
bass('wave.bass-ambient','Deep Foundation','Tiefes Fundament','Ambient',W,'wave.sub-foundation','R---------------','epic')
bass('wave.bass-chip','Chiptune Octaves','Chiptune-Oktaven','Electro',W,'wave.chip-bass','r.o.r.o.f.o.r.o.','pop')
bass('wave.bass-growl','Dubstep Growl','Dubstep-Growl','Electro',W,'wave.growl','R-----r-..R---f-|R-----r-..s-d-r-','vamp')
bass('poly.bass-italo','Italo Octaves','Italo-Oktaven','SynthPop',Y,'poly.ju60-bass','r.o.r.o.r.o.r.o.','trance')
bass('poly.bass-ballad','Warm Ballad Bass','Warmer Balladen-Bass','Pop',Y,'poly.jp8-deep-bass','R-------f---r-..','sad')
bass('poly.bass-unison','Unison Rock','Unisono-Rock','Rock',Y,'poly.p5-unison-bass','R-..r.r.R-..r.f.','rock')
bass('poly.bass-pluck','Pluck Funk','Pluck-Funk','Funk',Y,'poly.p5-pluck-bass','r..r..o.r.t.f..o','two',swing=54)
bass('fm.bass-motown','Motown Line','Motown-Linie','Soul',F,'fm.punch-bass','R..r.r..t.f.s.f.','fifties')
bass('fm.bass-techno','FM Techno','FM-Techno','Techno',F,'fm8.acid-fm-bass','..r...r...r.r.r.','vamp')
bass('fm.bass-eighties','Eighties Slap','Achtziger-Slap','SynthPop',F,'dx7rom.bass-1','R.rrR.r.o.rrR.fo','pop')
bass('fm.bass-lofi','Lo-Fi Sub','Lo-Fi-Sub','LoFi',F,'fm8.deep-sub','R-----..r--...d-','jazz',swing=60)
bass('fm.bass-latin','Tumbao','Tumbao','Latin',F,'dx7rom.bass-2','R--..f-.o--..f-.','latin')
bass('mono.bass-blues','Blues Shuffle','Blues-Shuffle','Blues',M,'mono.round-bass','r...t...f...s...|r...t...f...t...','blues',s8=0.16)
bass('mono.bass-jazz','Walking Bass','Walking Bass','Jazz',M,'mono.smooth-bass','r...t...f...a...|r...u...t...a...','jazz',s8=0.14)

# ---------------- Tasten (AF Keys) ----------------
KC='Keys'
comp('keys.pop-ballad','Pop Ballad','Pop-Ballade',KC,'Pop',K,'piano.concert-grand','b...x...b.x.x...|b...x...b...x-..','sad')
arp('keys.cinematic','Cinematic Arpeggio','Film-Arpeggio',KC,'Cinematic',K,'keys.ballad-grand','x.x.x.x.x.x.x.x.','0124','epic',base=55,gate=1.6)
comp('keys.house-piano','House Piano','House-Piano',KC,'House',K,'piano.bright-pop','X..x..x...x..x..|X..x..x..x..x.x.','house')
comp('keys.rock-eighths','Rock Eighths','Rock-Achtel',KC,'Rock',K,'keys.rock-grand','x.x.x.x.x.x.x.x.','rock')
arp('keys.classical','Alberti Figures','Alberti-Figuren',KC,'Classical',K,'keys.chamber-grand','xxxxxxxxxxxxxxxx','0212','fifties',base=55,gate=0.9)
comp('keys.jazz-comp','Jazz Comping','Jazz-Begleitung',KC,'Jazz',K,'keys.hall-grand','..x-....x-...x-.|x-...x-.....x-..','jazz',seventh=True,s8=0.15)
comp('keys.songwriter','Songwriter Quarters','Songwriter-Viertel',KC,'Folk',K,'keys.studio-upright','x...x...x...x...|x...x...x.x.x...','fifties')
comp('keys.boogie','Boogie Stride','Boogie-Stride',KC,'Blues',K,'piano.upright-saloon','b...x...b...x...|b...x...b.x.x...','blues',seventh=True,s8=0.16)
comp('keys.lofi','Lo-Fi Chords','Lo-Fi-Akkorde',KC,'LoFi',K,'keys.felt-upright','X------.....x---|X------...x-....','jazz',seventh=True,swing=60)
comp('keys.ragtime','Honky-Tonk Rag','Honky-Tonk-Rag',KC,'Folk',K,'keys.honky-tonk','b.x.b.x.b.x.b.xx','fifties',s8=0.1)
comp('keys.neo-soul','Neo-Soul Tines','Neo-Soul-Tines',KC,'Soul',K,'epiano.classic-tine','X--.....x-.x-...|X--...x-....x-..','gospel',seventh=True,swing=56)
comp('keys.hiphop-tines','Mellow Hip-Hop','Sanfter Hip-Hop',KC,'HipHop',K,'epiano.mellow-tine','X-----..x---....|X-----....x-x-..','sad',seventh=True,swing=58)
comp('keys.funk-tines','Funk Stabs','Funk-Stabs',KC,'Funk',K,'epiano.barking-tine','..x..x.x..x.x...|..x..x.x.x..x.x.','two',seventh=True,swing=55)
comp('keys.seventies','Seventies Ballad','Siebziger-Ballade',KC,'Soul',K,'keys.suitcase-tine','X-------x-------','sad',seventh=True)
comp('keys.yacht','Smooth Syncopation','Weiche Synkopen',KC,'Rock',K,'keys.phaser-tine','X--.x-..x--.x-..','pop',seventh=True)
arp('keys.eighties-ballad','Eighties Ballad','Achtziger-Ballade',KC,'SynthPop',K,'keys.chorus-tine','x.x.x.x.x.x.x.x.','0213','pop',gate=1.4)
comp('keys.wah-funk','Wah Funk','Wah-Funk',KC,'Funk',K,'keys.wah-tine','x.xx.x.xx.x.xx.x','vamp',seventh=True,swing=54)
comp('keys.reed-pop','British Pop','Britischer Pop',KC,'Rock',K,'epiano.reed','x...x...x...x...','fifties')
comp('keys.dirty-blues','Dirty Blues','Rauer Blues',KC,'Blues',K,'keys.dirty-reed','x..xx..xx..xx..x','blues',seventh=True,s8=0.14)
arp('keys.clav-funk','Clav Funk','Clav-Funk',KC,'Funk',K,'keys.funk-clav','x.xx.x.xx.xx.x.x','0102','two',base=48,gate=0.5,swing=55)
comp('keys.clav-disco','Disco Clav','Disco-Clav',KC,'Disco',K,'keys.wah-clav','.x.x.x.x.x.x.x.x','fifties',base=55)
comp('keys.clav-reggae','Reggae Skank','Reggae-Skank',KC,'Reggae',K,'keys.muted-clav','..x...x...x...x.','reggae')
arp('keys.baroque','Baroque Runs','Barocke Läufe',KC,'Classical',K,'keys.baroque-harpsichord','xxxxxxxxxxxxxxxx','01232123','fifties',gate=0.8)
comp('keys.gospel-piano','Gospel Piano','Gospel-Piano',KC,'Gospel',K,'keys.grand-tine-layer','X-----x.X---x-x.','gospel',seventh=True)
arp('keys.montuno','Piano Montuno','Piano-Montuno',KC,'Latin',K,'keys.historic-grand','x.xx.x.x.xx.x.x.','0213','latin',gate=0.6)
comp('fm.keys-eighties','DX Ballad','DX-Ballade',KC,'SynthPop',F,'dx7rom.e-piano-1','X-------x---x-..','pop',seventh=True)
comp('fm.keys-glass','Glass E-Piano','Glas-E-Piano',KC,'Pop',F,'fm8.glass-epiano','X--.x-..x--.x-..','sad',seventh=True)
comp('fm.keys-clav','FM Clav Funk','FM-Clav-Funk',KC,'Funk',F,'fm8.funk-clav-wah','x.xx.x.xx.x.xx.x','two',swing=55,base=55)
comp('fm.keys-tines','Vintage Tines','Vintage-Tines',KC,'Soul',F,'fm8.vintage-tines','X-----..x---x-..','gospel',seventh=True)

# ---------------- Orgel (AF Organ) ----------------
OC='Organ'
comp('organ.jazz-comp','Jazz Trio Comp','Jazz-Trio-Begleitung',OC,'Jazz',O,'organ.jazz-trio','..x-....x-...x-.|x-...x-.....x-..','jazz',seventh=True,s8=0.15)
comp('organ.jazz-walk','Walking Organ','Walking-Orgel',OC,'Jazz',O,'organ.jazz-walking','b...x-..b...x-..|b..x-...b.x-....','jazz',seventh=True,s8=0.15)
comp('organ.jazz-funk','Organ Funk','Orgel-Funk',OC,'Funk',O,'organ.jazz-funk','..x..x.x..x.x...|..x..x.x.x..x.x.','two',seventh=True,swing=55)
comp('organ.soul','Soul Chords','Soul-Akkorde',OC,'Soul',O,'organ.jazz-soul','X--.....x-.x-...|X--...x-....x-..','gospel',seventh=True)
comp('organ.gospel-full','Sunday Morning','Sonntagmorgen',OC,'Gospel',O,'organ.full-gospel','X-----x.X---x-x.','gospel',seventh=True)
comp('organ.gospel-shout','Gospel Shout','Gospel-Shout',OC,'Gospel',O,'organ.gospel-shout','x.x.X-..x.x.X-..','blues',seventh=True)
comp('organ.motown','Motown Pads','Motown-Flächen',OC,'Soul',O,'organ.gospel-motown','X--.x-..x--.x-..','fifties')
comp('organ.rock-power','Rock Sustain','Rock-Liegetöne',OC,'Rock',O,'organ.rock','X---------------','rock',base=55)
comp('organ.rock-riff','Hard Rock Riff','Hard-Rock-Riff',OC,'Rock',O,'organ.rock-hard','x.x.x.x.x.x.x.x.|x.x.x.x.X-..X-..','rock',base=55)
comp('organ.blues-shuffle','Blues Shuffle','Blues-Shuffle',OC,'Blues',O,'organ.rock-blues','x..xx..xx..xx..x','blues',seventh=True,s8=0.14)
arp('organ.prog','Prog Arpeggio','Prog-Arpeggio',OC,'Rock',O,'organ.rock-prog','xxxxxxxxxxxxxxxx','01232123','epic',gate=0.9)
comp('organ.sixties','Sixties Beat','Sechziger-Beat',OC,'Rock',O,'organ.rock-sixties','x...x...x...x...','fifties')
comp('organ.ballad','Soft Ballad Pad','Weiche Balladen-Fläche',OC,'Pop',O,'organ.soft-ballad','X---------------','sad')
comp('organ.reggae-bubble','Reggae Bubble','Reggae-Bubble',OC,'Reggae',O,'organ.ballad-reggae','..xx..xx..xx..xx','reggae')
comp('organ.garage','Garage Stabs','Garage-Stabs',OC,'Rock',O,'organ.combo-vox-garage','..x...x...x...x.|..x...x..x..x.x.','rock')
mel('organ.surf','Surf Melody','Surf-Melodie',OC,'Rock',O,'organ.combo-vox-surf','4/.75 5/.75 7/.5 5/.5 4/.5 2/1 | 0/.75 2/.75 4/.5 2/1 0/1',2,base=72)
comp('organ.ska','Ska Upstrokes','Ska-Offbeats',OC,'Reggae',O,'organ.combo-farfisa-ska','..x...x...x...x.','fifties')
mel('organ.sixties-lead','Farfisa Hook','Farfisa-Hook',OC,'Pop',O,'organ.combo-farfisa-sixties','4/1 2/.5 4/.5 5/1 4/1 | 2/1 1/.5 2/.5 0/2',2,base=72)
pad('organ.cathedral','Cathedral Chorale','Kathedralen-Choral','Classical',O,'organ.cathedral','fifties',base=55,cat=OC,top=True)
pad('organ.church-pad','Warm Church Pad','Warme Kirchen-Fläche','Ambient',O,'organ.church-warm-pad','epic',base=55,cat=OC)
comp('organ.house','House Organ','House-Orgel',OC,'House',O,'organ.fx-chord-pad','X..x..x...x..x..|X..x..x..x..x.x.','house')
comp('organ.late-night','Late Night','Spät in der Nacht',OC,'LoFi',O,'organ.jazz-late-night','X------.....x---|X------...x-....','jazz',seventh=True,swing=60)

# ---------------- Flächen ----------------
pad('poly.pad-soft','Soft Analog Pad','Weiche Analog-Fläche','Ambient',Y,'poly.p5-soft-pad','epic')
pad('poly.pad-juno-strings','Juno Strings','Juno-Streicher','SynthPop',Y,'poly.ju60-strings','pop',top=True)
pad('poly.pad-silk','Silk Strings','Seidene Streicher','Cinematic',Y,'poly.jp8-silk-strings','sad',top=True)
pad('poly.pad-warm-strings','Warm Strings','Warme Streicher','Pop',Y,'poly.obx-warm-strings','fifties')
pad('poly.pad-eighties','Eighties Pad','Achtziger-Fläche','SynthPop',Y,'poly.ju60-eighties-pad','trance',half=True)
pad('poly.pad-glass','Glass Pad','Glas-Fläche','Ambient',Y,'poly.jp8-glass-pad','sad',seventh=True)
pad('poly.pad-choir','Analog Choir','Analog-Chor','Cinematic',Y,'poly.obx-binaural-choir','epic',top=True)
pad('poly.pad-dark','Dark Pad','Dunkle Fläche','Techno',Y,'poly.ju60-dark-pad','vamp',base=55)
pad('poly.pad-sweep','Filter Sweep','Filterfahrt','Trance',Y,'poly.p5-filter-sweep-pad','trance')
pad('wave.pad-pwm','PWM Strings','PWM-Streicher','SynthPop',W,'wave.pwm-strings','pop')
pad('wave.pad-shimmer','Spectral Shimmer','Spektral-Schimmer','Ambient',W,'wave.spectral-shimmer','epic',seventh=True)
pad('wave.pad-choir','Digital Choir','Digital-Chor','Cinematic',W,'wave.ppg-choir','sad',top=True)
pad('wave.pad-drift','Drifting Pad','Treibende Fläche','Ambient',W,'wave.drift-pad','two')
pad('wave.pad-warm','Warm Pad','Warme Fläche','Pop',W,'wave.warm-pad','fifties',half=True)
pad('wave.pad-glass','Glass Pad','Glas-Fläche','House',W,'wave.glass-pad','house',seventh=True)
pad('fm.pad-spectral','Spectral Pad','Spektral-Fläche','Ambient',F,'fm8.spectral-pad','epic')
pad('fm.pad-ensemble','Saw Ensemble','Sägezahn-Ensemble','Trance',F,'fm8.saw-ensemble-pad','trance',half=True)
pad('fm.pad-air','Air Choir','Luft-Chor','Cinematic',F,'fm8.air-choir','sad',top=True)
pad('fm.pad-strings','Wide Strings','Breite Streicher','Pop',F,'fm8.wide-strings','pop',top=True)
mel('mono.pad-swell','Warm Swell','Warmes Anschwellen','Pads','Ambient',M,'mono.warm-swell','0/4 4/4 2/4 -1/4',4,base=60)
mel('mono.pad-strings','Solo Strings','Solo-Streicher','Pads','Cinematic',M,'mono.wide-strings','0/2 4/2 7/3 6/1 5/2 4/2 2/4',4,base=60)

# ---------------- Leads ----------------
LC='Leads'
M1='4/1 2/.5 4/.5 5/1 4/1 | 2/1 1/.5 2/.5 0/2'
M2='7/.5 7/.5 4/.5 7/.5 6/.5 6/.5 4/.5 6/.5 | 5/.5 5/.5 2/.5 5/.5 4/1 2/1 | 7/.5 7/.5 4/.5 7/.5 9/.5 9/.5 7/.5 9/.5 | 8/.5 7/.5 5/.5 4/.5 7/2'
M3='0/.5 r/.5 4/.5 2/1 r/.5 0/.5 -1/.5 | 0/1.5 2/.5 r/2'
M4='4/.5 5/.5 7/1 9/.5 7/.5 5/1 | 4/.5 2/.5 4/1 0/2'
M5='0/1 4/1 2/1 4/1 | 0/1 5/1 4/2 | 0/1 4/1 2/1 4/1 | 6/1 5/1 4/2'
M6='0/.25 2/.25 4/.25 r/.25 4/.5 6/.25 7/.75 r/.5 6/.25 4/.25 2/.5 | 0/.5 r/.5 4/.25 2/.25 0/.5 -1/.5 0/1.5'
M7='4/4 2/2 7/2 5/4 4/4'
M8='4/.75 5/.75 7/.5 5/.5 4/.5 2/1 | 0/.75 2/.75 4/.5 2/1 0/1'
M9='0/.5 2/.5 4/.5 6/.5 7/.5 6/.5 4/.5 5/.5 | 3/.5 4/.5 2/.5 1/.5 0/1 r/1'
M10='7/.5 4/.25 7/.25 9/.5 7/.5 4/.5 2/.5 4/1 | 7/.5 4/.25 7/.25 11/.5 9/.5 7/1 4/1'
M11='r/.5 4/.5 4/.5 2/.5 4/1 r/1 | r/.5 2/.5 2/.5 0/.5 2/1 0/1'
M12='0/2 4/2 7/3 6/1 5/2 4/2 2/4'
M13='r/.5 4/.5 6/.5 7/1 6/.5 4/1 | 2/.5 4/.5 2/.5 0/1.5 r/1'
M14='0/.75 0/.75 2/.5 r/.5 4/.75 2/.75 | 0/.75 0/.75 2/.5 r/.5 -1/.75 0/.75'
M15='7/1.5 6/.5 4/1 2/1 | 4/1.5 2/.5 0/2 | 7/1.5 6/.5 4/1 6/1 | 7/3 r/1'
M16='0/.5 4/.5 7/.5 4/.5 9/.5 7/.5 4/.5 2/.5 | 0/.5 4/.5 7/.5 11/.5 9/1 7/1'
mel('mono.lead-pop','Pop Hook','Pop-Hook',LC,'Pop',M,'mono.classic-lead',M1,2)
mel('mono.lead-rock','Rock Solo','Rock-Solo',LC,'Rock',M,'mono.sync-lead',M4,2)
mel('mono.lead-ambient','Singing Line','Singende Linie',LC,'Ambient',M,'mono.singing-lead',M7,4)
mel('mono.lead-reggae','Melodica Line','Melodica-Linie',LC,'Reggae',M,'mono.square-lead',M11,2)
mel('mono.lead-gfunk','West Coast Whistle','Westküsten-Pfeifen',LC,'HipHop',M,'mono.glide-lead',M3,2,base=84)
mel('mono.lead-funk','Funk Squiggle','Funk-Schnörkel',LC,'Funk',M,'mono.brass-lead',M6,2,swing=54)
mel('mono.lead-latin','Flute Dance','Flöten-Tanz',LC,'Latin',M,'mono.soft-flute',M8,2)
mel('mono.lead-blues','Blues Lick','Blues-Lick',LC,'Blues',M,'mono.tape-lead',M13,2,s8=0.15)
mel('wave.lead-trance','Trance Anthem','Trance-Hymne',LC,'Trance',W,'wave.wide-saw',M2,4)
mel('wave.lead-house','Vowel Riff','Vokal-Riff',LC,'House',W,'wave.vowel-lead',M14,2,base=60)
mel('wave.lead-synthpop','Glass Melody','Glas-Melodie',LC,'SynthPop',W,'wave.glass-lead',M5,4)
mel('wave.lead-anthem','Festival Lead','Festival-Lead',LC,'Trance',W,'wave.supersaw-anthem',M15,4)
mel('wave.lead-chip','Chip Hook','Chip-Hook',LC,'Electro',W,'wave.chip-lead',M10,2)
mel('wave.lead-jazz','Soft Jazz Line','Sanfte Jazz-Linie',LC,'Jazz',W,'wave.soft-lead',M9,2,s8=0.15)
mel('wave.lead-dnb','Screamer','Schreier',LC,'DrumAndBass',W,'wave.screamer',M16,2)
mel('poly.lead-sync','Sync Blues','Sync-Blues',LC,'Blues',Y,'poly.jp8-sync-lead',M13,2,s8=0.14)
mel('poly.lead-unison','Unison Hook','Unisono-Hook',LC,'Rock',Y,'poly.obx-unison-lead',M16,2)
mel('poly.lead-whistle','Whistle Lead','Pfeif-Lead',LC,'HipHop',Y,'poly.p5-whistle-lead',M11,2,base=84)
mel('poly.lead-square','Square Theme','Rechteck-Thema',LC,'SynthPop',Y,'poly.ju60-square-lead',M15,4)
mel('fm.lead-filter','Filter FM Line','Filter-FM-Linie',LC,'Funk',F,'fm8.filter-lead',M6,2,swing=54)
mel('fm.lead-saw','Wide Saw Theme','Breites Sägezahn-Thema',LC,'Trance',F,'fm8.saw-lead',M2,4)
mel('fm.lead-breath','Breath Lead','Hauch-Lead',LC,'Ambient',F,'fm8.breath-lead',M12,4)
mel('fm.lead-dx','DX Lead','DX-Lead',LC,'SynthPop',F,'dx7rom.syn-lead-1',M5,4)
mel('fm.lead-flute','FM Flute','FM-Flöte',LC,'Classical',F,'dx7rom.flute-1',M8,2)

# ---------------- Sequenzen & Arpeggios ----------------
SC='Sequences'
arp('mono.seq-berlin','Berlin School','Berliner Schule',SC,'Ambient',M,'mono.curtis-sequence','x.x.x.x.x.x.x.x.','04142434','vamp',base=48,gate=0.7)
arp('mono.seq-bandpass','Bandpass Plucks','Bandpass-Plucks',SC,'House',M,'mono.bandpass-pluck','x..x..x.x..x..x.','0213','house',gate=0.6)
arp('mono.seq-bounce','Bouncing Sequence','Hüpfende Sequenz',SC,'SynthPop',M,'mono.bouncing-sequence','xxxxxxxxxxxxxxxx','0303','pop',base=48,gate=0.5)
arp('mono.seq-arp','Sixteenth Arp','Sechzehntel-Arp',SC,'Trance',M,'mono.arp-pluck','xxxxxxxxxxxxxxxx','012321','trance',gate=0.6)
arp('mono.seq-dark','Dark Sequence','Dunkle Sequenz',SC,'Techno',M,'mono.dark-sequence','x.xx.xx.x.xx.xx.','0102','vamp',base=36,gate=0.5)
arp('mono.seq-resonant','Resonant Steps','Resonante Schritte',SC,'Techno',M,'mono.resonant-steps','xxxxxxxxxxxxxxxx','0012','vamp',base=36,gate=0.4)
arp('mono.seq-glass','Glass Sequence','Glas-Sequenz',SC,'Cinematic',M,'mono.glass-sequence','x.x.x.x.x.x.x.x.','0241','epic',gate=0.9)
arp('poly.seq-juno','Juno Arp Pulse','Juno-Arp-Puls',SC,'SynthPop',Y,'poly.ju60-arp-pulse','xxxxxxxxxxxxxxxx','0123','pop',gate=0.6)
comp('poly.seq-gated','Gated Chords','Gate-Akkorde',SC,'Trance',Y,'poly.p5-gated-chords','x.xx.xx.x.xx.xx.','trance')
arp('poly.seq-eighths','Eighth Sequence','Achtel-Sequenz',SC,'Electro',Y,'poly.jp8-eighth-sequence','x.x.x.x.x.x.x.x.','0213','two',base=48,gate=0.7)
comp('poly.seq-stab','Sequence Stabs','Sequenz-Stabs',SC,'House',Y,'poly.obx-sequence-stab','X..x..x...x..x..','house')
arp('poly.seq-bubble','Bubble Sequence','Blubber-Sequenz',SC,'Disco',Y,'poly.ju60-bubble-seq','xxxxxxxxxxxxxxxx','0213','fifties',gate=0.4)
arp('poly.seq-bells','Arp Bells','Arp-Glocken',SC,'Cinematic',Y,'poly.p5-arp-bells','x.x.x.x.x.x.x.x.','012345','epic',gate=1.2)
comp('poly.seq-trance-gate','Trance Gate','Trance-Gate',SC,'Trance',Y,'poly.jp8-trance-gate','xxx.xxx.xxx.xx.x','trance')
arp('poly.seq-pulse','Pulse Arp','Puls-Arp',SC,'Techno',Y,'poly.obx-pulse-arp','x.xx.x.xx.x.xx.x','0120','vamp',gate=0.5)
arp('wave.seq-pluck','Wave Pluck','Wave-Pluck',SC,'House',W,'wave.wave-pluck','x..x..x.x..x..x.','0241','house',gate=0.7)
arp('wave.seq-mallet','Mallet Pattern','Mallet-Muster',SC,'Ambient',W,'wave.mallet','x.x.x.x.x.x.x.x.','024135','epic',gate=1.0)
arp('wave.seq-8bit','8-Bit Arpeggio','8-Bit-Arpeggio',SC,'Electro',W,'wave.8bit-keys','xxxxxxxxxxxxxxxx','0123','pop',gate=0.5)
arp('wave.seq-harp','Harp Glissando','Harfen-Glissando',SC,'Classical',W,'wave.harp','xxxxxxxxxxxxxxxx','01234565','fifties',base=55,gate=1.5)
arp('wave.seq-marimba','Marimba Pattern','Marimba-Muster',SC,'Latin',W,'wave.marimba','x.xx.x.x.xx.x.x.','0213','latin',gate=0.6)
arp('wave.seq-steps','Wave Sequence','Wave-Sequenz',SC,'Techno',W,'wave.wave-sequence','x.x.x.x.x.x.x.x.','0303','vamp',base=48,gate=0.8)
arp('fm.seq-pluck','FM Arp Pluck','FM-Arp-Pluck',SC,'Trance',F,'fm8.arp-pluck','xxxxxxxxxxxxxxxx','012321','trance',gate=0.5)
arp('fm.seq-marimba','FM Marimba','FM-Marimba',SC,'Latin',F,'fm.marimba','x.xx.x.x.xx.x.x.','0213','latin',gate=0.6)
arp('fm.seq-musicbox','Music Box','Spieluhr',SC,'Cinematic',F,'fm8.music-box','x.x.x.x.x.x.x.x.','024135','sad',base=72,gate=1.2)
arp('fm.seq-bells','Ring Bells','Ringglocken',SC,'Ambient',F,'fm8.ring-bells','x...x...x...x...','0241','epic',base=72,gate=3.0)
arp('fm.seq-vibes','Vibraphone','Vibrafon',SC,'Jazz',F,'dx7rom.vibe-1','x.x.x.x.x.x.x.x.','0213','jazz',seventh=True,gate=1.5)
arp('fm.seq-koto','Koto Pattern','Koto-Muster',SC,'Cinematic',F,'dx7rom.koto','x.xx.x.xx.x.x.x.','0214','two',gate=0.9)

body='\n'.join(L)
open(OUT,'w',encoding='utf-8',newline='\n').write('''using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Loops;

/// <summary>Musikrichtung eines mitgelieferten Loops (für Anzeige und Suche).</summary>
public enum LoopGenre
{
    /// <summary>Pop.</summary>
    Pop,

    /// <summary>Rock.</summary>
    Rock,

    /// <summary>Funk.</summary>
    Funk,

    /// <summary>Soul.</summary>
    Soul,

    /// <summary>Gospel.</summary>
    Gospel,

    /// <summary>Jazz.</summary>
    Jazz,

    /// <summary>Blues.</summary>
    Blues,

    /// <summary>Folk und Country.</summary>
    Folk,

    /// <summary>Hip-Hop.</summary>
    HipHop,

    /// <summary>Lo-Fi.</summary>
    LoFi,

    /// <summary>Trap.</summary>
    Trap,

    /// <summary>House.</summary>
    House,

    /// <summary>Techno.</summary>
    Techno,

    /// <summary>Trance.</summary>
    Trance,

    /// <summary>Drum &amp; Bass.</summary>
    DrumAndBass,

    /// <summary>Electro, Breaks, Chiptune.</summary>
    Electro,

    /// <summary>Synth-Pop.</summary>
    SynthPop,

    /// <summary>Disco.</summary>
    Disco,

    /// <summary>Reggae und Ska.</summary>
    Reggae,

    /// <summary>Latin.</summary>
    Latin,

    /// <summary>Klassik.</summary>
    Classical,

    /// <summary>Film.</summary>
    Cinematic,

    /// <summary>Ambient.</summary>
    Ambient,
}

/// <summary>
/// Die mitgelieferten Loops für die Instrumente von AF.MIXER (AF Pads, AF Mono, AF Keys, AF Organ, AF Poly, AF Wave, FM):
/// eigene Muster quer durch die Musikrichtungen, als Daten beschrieben und beim Vorhören oder Einfügen mit dem
/// genannten Klang in Tempo und Tonart des Projekts gerechnet. Erzeugt aus tools/gen_loops.py.
/// </summary>
public static partial class LoopLibrary
{
    private static List<GeneratedLoopDefinition> CreateFactoryLoops() =>
    [
'''+body+'''
    ];

    // Akkordfolge je Takt (Stufen der Tonleiter, 0 = Grundton) für Dur und Moll.
    private static int[] Degrees(string progression, bool isMinor) => progression switch
    {
        "sad" => isMinor ? [0, 3, 5, 4] : [5, 3, 0, 4],
        "jazz" => isMinor ? [1, 4, 0, 0] : [1, 4, 0, 5],
        "vamp" => [0, 0, 0, 0],
        "two" => [0, 0, 3, 3],
        "rock" => isMinor ? [0, 6, 5, 6] : [0, 3, 4, 3],
        "fifties" => isMinor ? [0, 5, 3, 4] : [0, 5, 3, 4],
        "house" => isMinor ? [0, 2, 6, 5] : [0, 5, 1, 4],
        "reggae" => [0, 3, 0, 4],
        "gospel" => isMinor ? [0, 3, 6, 4] : [0, 3, 1, 4],
        "trance" => isMinor ? [0, 5, 2, 4] : [0, 4, 1, 3],
        "epic" => isMinor ? [0, 2, 6, 5] : [0, 4, 1, 3],
        "latin" => isMinor ? [0, 3, 4, 0] : [0, 1, 4, 0],
        "blues" => [0, 3, 0, 4],
        _ => isMinor ? [0, 5, 2, 6] : [0, 4, 5, 3],
    };

    private static string[] Cells(string cells) => cells.Split('|');

    // Das C unter der gewünschten Lage: Nur von dort aus gezählt stimmt die Tonart, die Lage selbst regelt FoldInto.
    private static int octaveStart(int baseNote) => baseNote - (baseNote % 12);

    private static int FoldInto(int note, int low, int high)
    {
        while (note < low)
        {
            note += 12;
        }

        while (note > high)
        {
            note -= 12;
        }

        return note;
    }

    // Länge einer Note im Raster: sie reicht über die folgenden Haltezeichen „-“.
    private static double HeldSteps(string cell, int step)
    {
        int held = 1;
        while (step + held < cell.Length && cell[step + held] == '-')
        {
            held++;
        }

        return held;
    }

    private static int DrumNote(char voice) => voice switch
    {
        'K' => 36,
        'R' => 37,
        'S' => 38,
        'C' => 39,
        'L' => 41,
        'H' => 42,
        'A' => 44,
        'M' => 45,
        'O' => 46,
        'T' => 48,
        'Y' => 49,
        'D' => 51,
        'Q' => 52,
        'P' => 54,
        'B' => 56,
        _ => 36,
    };

    // Schlagzeug als Raster: je Stimme eine Zeile mit 16 Schritten je Takt (X = betont, x = normal, o = leise).
    private static List<NoteDefinition> Grid(int bars, (char Voice, string Pattern)[] lines)
    {
        List<NoteDefinition> notes = [];
        foreach ((char voice, string pattern) in lines)
        {
            string[] cells = Cells(pattern);
            for (int bar = 0; bar < bars; bar++)
            {
                string cell = cells[bar % cells.Length];
                for (int step = 0; step < Math.Min(16, cell.Length); step++)
                {
                    double velocity = cell[step] switch { 'X' => 1.0, 'x' => 0.78, 'o' => 0.42, _ => 0.0 };
                    if (velocity > 0)
                    {
                        notes.Add(Note((bar * 4.0) + (step * 0.25), 0.2, DrumNote(voice), velocity));
                    }
                }
            }
        }

        return notes;
    }

    // Basslinie: r Grundton, o Oktave, f Quinte, t Terz, s Septime, u/d Nachbartöne, a Leitton zum nächsten Takt; Großbuchstabe = betont.
    private static List<NoteDefinition> Bass(int keyRoot, bool isMinor, int bars, string cells, string progression, int baseNote)
    {
        int[] degrees = Degrees(progression, isMinor);
        string[] patterns = Cells(cells);
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < bars; bar++)
        {
            int degree = degrees[bar % degrees.Length];
            int root = FoldInto(ScaleNote(keyRoot, isMinor, baseNote, degree), baseNote - 3, baseNote + 8);
            int nextRoot = FoldInto(ScaleNote(keyRoot, isMinor, baseNote, degrees[(bar + 1) % degrees.Length]), baseNote - 3, baseNote + 8);
            string cell = patterns[bar % patterns.Length];
            for (int step = 0; step < Math.Min(16, cell.Length); step++)
            {
                char mark = cell[step];
                int? note = char.ToLowerInvariant(mark) switch
                {
                    'r' => root,
                    'o' => root + 12,
                    'f' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 4) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    't' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 2) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    's' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 6) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    'u' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 1) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    'd' => root + (ScaleNote(keyRoot, isMinor, 0, degree - 1) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    'a' => nextRoot - 1,
                    _ => null,
                };
                if (note is int number)
                {
                    double held = HeldSteps(cell, step);
                    notes.Add(Note((bar * 4.0) + (step * 0.25), held > 1 ? (held * 0.25) - 0.03 : 0.2, number, char.IsUpper(mark) ? 0.95 : 0.76));
                }
            }
        }

        return notes;
    }

    // Akkordtöne einer Stufe, eng um die Grundlage gelegt (weiche Stimmführung von Akkord zu Akkord).
    private static int[] Voicing(int keyRoot, bool isMinor, int degree, int baseNote, bool withSeventh)
    {
        int count = withSeventh ? 4 : 3;
        int[] tones = new int[count];
        for (int index = 0; index < count; index++)
        {
            tones[index] = FoldInto(ScaleNote(keyRoot, isMinor, octaveStart(baseNote), degree + (index * 2)), baseNote - 5, baseNote + 6);
        }

        Array.Sort(tones);
        return tones;
    }

    // Begleitung: x Akkord, X betont, b Basston, „-“ hält den Klang.
    private static List<NoteDefinition> Comp(int keyRoot, bool isMinor, int bars, string cells, string progression, int baseNote, bool withSeventh)
    {
        int[] degrees = Degrees(progression, isMinor);
        string[] patterns = Cells(cells);
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < bars; bar++)
        {
            int degree = degrees[bar % degrees.Length];
            int[] chord = Voicing(keyRoot, isMinor, degree, baseNote, withSeventh);
            int bassNote = FoldInto(ScaleNote(keyRoot, isMinor, octaveStart(baseNote) - 24, degree), baseNote - 27, baseNote - 16);
            string cell = patterns[bar % patterns.Length];
            for (int step = 0; step < Math.Min(16, cell.Length); step++)
            {
                char mark = cell[step];
                if (mark is not ('x' or 'X' or 'b'))
                {
                    continue;
                }

                double held = HeldSteps(cell, step);
                double length = held > 1 ? (held * 0.25) - 0.04 : 0.22;
                double start = (bar * 4.0) + (step * 0.25);
                if (mark == 'b')
                {
                    notes.Add(Note(start, Math.Max(length, 0.45), bassNote, 0.8));
                    continue;
                }

                double velocity = mark == 'X' ? 0.86 : 0.68;
                for (int tone = 0; tone < chord.Length; tone++)
                {
                    notes.Add(Note(start, length, chord[tone], velocity - (tone == chord.Length - 1 ? 0.0 : 0.05)));
                }
            }
        }

        return notes;
    }

    // Arpeggio: an jedem „x“ der nächste Ton aus der Reihenfolge (Ziffer = Akkordton, ab der Akkordgröße eine Oktave höher).
    private static List<NoteDefinition> Arp(int keyRoot, bool isMinor, int bars, string cells, string order, string progression, int baseNote, bool withSeventh, double gate)
    {
        int[] degrees = Degrees(progression, isMinor);
        string[] patterns = Cells(cells);
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < bars; bar++)
        {
            int[] chord = Voicing(keyRoot, isMinor, degrees[bar % degrees.Length], baseNote, withSeventh);
            string cell = patterns[bar % patterns.Length];
            int position = 0;
            for (int step = 0; step < Math.Min(16, cell.Length); step++)
            {
                if (cell[step] is not ('x' or 'X'))
                {
                    continue;
                }

                int index = order[position % order.Length] - '0';
                int note = chord[index % chord.Length] + (12 * (index / chord.Length));
                bool isAccent = position % 4 == 0;
                notes.Add(Note((bar * 4.0) + (step * 0.25), Math.Min(0.25 * gate, (bars * 4.0) - ((bar * 4.0) + (step * 0.25))), note, isAccent ? 0.84 : 0.62));
                position++;
            }
        }

        return notes;
    }

    // Fläche: ein weiter Akkord je Takt (oder halbem Takt), auf Wunsch mit einer ruhigen Oberstimme.
    private static List<NoteDefinition> Pad(int keyRoot, bool isMinor, int bars, string progression, int baseNote, bool withSeventh, bool isHalfBar, bool withTopLine)
    {
        int[] degrees = Degrees(progression, isMinor);
        List<NoteDefinition> notes = [];
        double chordBeats = isHalfBar ? 2.0 : 4.0;
        int chordCount = (int)(bars * 4.0 / chordBeats);
        for (int index = 0; index < chordCount; index++)
        {
            // Halbe Takte: der zweite Akkord eines Takts liegt eine Terz höher (Bewegung ohne neue Harmonie).
            int degree = degrees[(isHalfBar ? index / 2 : index) % degrees.Length] + (isHalfBar && index % 2 == 1 ? 2 : 0);
            int[] chord = Voicing(keyRoot, isMinor, degree, baseNote, withSeventh);
            double start = index * chordBeats;
            notes.Add(Note(start, chordBeats - 0.05, FoldInto(ScaleNote(keyRoot, isMinor, octaveStart(baseNote) - 24, degree), baseNote - 27, baseNote - 16), 0.62));
            foreach (int tone in chord)
            {
                notes.Add(Note(start, chordBeats - 0.05, tone, 0.6));
            }

            if (withTopLine)
            {
                notes.Add(Note(start + (chordBeats / 2.0), (chordBeats / 2.0) - 0.05, chord[index % chord.Length] + 12, 0.5));
            }
        }

        return notes;
    }

    // Melodie aus „Stufe/Länge“ (r = Pause, | nur zur Gliederung), Stufen der Tonleiter ab dem Grundton.
    private static List<NoteDefinition> Melody(int keyRoot, bool isMinor, string tokens, int baseNote)
    {
        List<NoteDefinition> notes = [];
        double position = 0.0;
        int tonic = FoldInto(octaveStart(baseNote) + keyRoot, baseNote - 5, baseNote + 6) - keyRoot;
        foreach (string token in tokens.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token == "|")
            {
                continue;
            }

            int slash = token.IndexOf('/', StringComparison.Ordinal);
            double length = double.Parse(token[(slash + 1)..], CultureInfo.InvariantCulture);
            string degreeText = token[..slash];
            if (degreeText != "r")
            {
                int degree = int.Parse(degreeText, CultureInfo.InvariantCulture);
                notes.Add(Note(position, Math.Max(0.1, length - 0.04), ScaleNote(keyRoot, isMinor, tonic, degree), degree % 7 == 0 ? 0.82 : 0.72));
            }

            position += length;
        }

        return notes;
    }

    // Swing auf Achteln: Töne auf der „Und“ rücken nach hinten (0,167 = Triole).
    private static List<NoteDefinition> Swing8(List<NoteDefinition> notes, double amountBeats)
    {
        foreach (NoteDefinition note in notes)
        {
            double inBeat = note.StartBeat - Math.Floor(note.StartBeat);
            if (Math.Abs(inBeat - 0.5) < 1e-6)
            {
                note.StartBeat += amountBeats;
                note.LengthBeats = Math.Max(0.1, note.LengthBeats - amountBeats);
            }
        }

        return notes;
    }
}
''')
print(len(L))
