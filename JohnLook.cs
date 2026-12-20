// JohnLook for RDR2 Co-op 0.9.3. Local John appearance repair, including during story missions.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using RDR2;
using RDR2.Native;
using RDR2Coop.Net;

namespace Piec {
internal static class Profile {
    public const uint John=0x00B69710, Arthur=0x0D7114C9;
    // Companions worn with Co-op Appear as (1.5.11): outfit slots only, no face repair (their heads are their own).
    public static readonly uint Charles=Joaat("cs_charlessmith"), Sadie=Joaat("cs_mrsadler");
    public const string OlderJackModelName="player_jack";
    public static readonly uint OlderJack=Joaat(OlderJackModelName);
    public static string CompanionName(uint model)=>model==Charles?"Charles":model==Sadie?"Sadie":null;
    // Online bodies that can wear a companion's face (prototype): Charles on mp_male, Sadie on mp_female.
    public static readonly uint MpMale=Joaat("mp_male"), MpFemale=Joaat("mp_female");
    public static uint CompanionFor(uint online)=>online==MpMale?Charles:online==MpFemale?Sadie:0;
    public static uint Joaat(string s) {
        uint h=0;
        foreach(char c in s.ToLowerInvariant()){h+=c;h+=h<<10;h^=h>>6;}
        h+=h<<3;h^=h>>11;h+=h<<15;return h;
    }
    public static void Check(Appearance a) {
        if(!ManagedModel(a.Model)||a.Tags==null||a.Tags.Count<5||a.Tags.Count>Appearance.MaxTags)
            throw new InvalidDataException("Unsupported model or piece count");
        int parts=0;
        foreach(var t in a.Tags) if(t.Drawable!=0) parts++;
        if(parts<5) throw new InvalidDataException("Incomplete components");
    }
    public static bool ManagedModel(uint model)=>MenuTabs.CharacterOf(model)!=Who.Other;
    public static byte[] Encode(Appearance a) {
        Check(a);
        using var stream=new MemoryStream();
        using var w=new BinaryWriter(stream);
        w.Write(0x314B4C4A); w.Write(a.Model); w.Write((byte)a.Tags.Count);
        foreach(var t in a.Tags) {
            w.Write(t.Drawable); w.Write(t.Albedo); w.Write(t.Normal); w.Write(t.Material);
            w.Write(t.Palette); w.Write(t.Tint0); w.Write(t.Tint1); w.Write(t.Tint2);
        }
        w.Write(SHA256.HashData(stream.ToArray()));
        return stream.ToArray();
    }
    public static Appearance Read(string path) {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<41 || stream.Length>41+23*Appearance.MaxTags) throw new InvalidDataException("Size");
        using var r=new BinaryReader(stream);
        var expected=SHA256.HashData(r.ReadBytes((int)stream.Length-32));
        if(!CryptographicOperations.FixedTimeEquals(expected,r.ReadBytes(32))) throw new InvalidDataException("Checksum");
        stream.Position=0;
        if(r.ReadUInt32()!=0x314B4C4A) throw new InvalidDataException("Header");
        var a=new Appearance {Model=r.ReadUInt32(),Tags=new()};
        int n=r.ReadByte();
        if(stream.Length!=41+n*23) throw new InvalidDataException("Tag length");
        for(int i=0;i<n;i++) a.Tags.Add(new MetaTag {
            Drawable=r.ReadUInt32(), Albedo=r.ReadUInt32(), Normal=r.ReadUInt32(), Material=r.ReadUInt32(),
            Palette=r.ReadUInt32(), Tint0=r.ReadByte(), Tint1=r.ReadByte(), Tint2=r.ReadByte()
        });
        Check(a); return a;
    }
    public static Action<string> Trace;   // JohnLook's log while the script runs (1.6.3: every .look/.face write is logged)
    public static void Save(string path, Appearance a) {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllBytes(tmp,Encode(a));
            if(Read(tmp).Signature()!=a.Signature()) throw new IOException("Verification failed");
            CommitFile(tmp,path);
            Trace?.Invoke($"look saved: {Path.GetFileName(path)} model={a.Model:X8} pieces={a.Tags.Count} ID={a.Signature():X8}");
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
    public static void SaveLines(string path,IEnumerable<string> lines){
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllLines(tmp,lines);
            CommitFile(tmp,path);
        } finally { if(File.Exists(tmp))File.Delete(tmp); }
    }
    static void CommitFile(string tmp,string path){
        if(File.Exists(path)){
            string stagedBackup=tmp+".bak";
            try{
                File.Copy(path,stagedBackup);
                File.Move(stagedBackup,path+".bak",true);
            }finally{ if(File.Exists(stagedBackup))File.Delete(stagedBackup); }
        }
        File.Move(tmp,path,true);
    }
    public static void TrimLegacyBackups(string root){
        if(!Directory.Exists(root))return;
        // Keep at most two old format backups per file, plus the single current .bak.
        var backups=new List<(string target,FileInfo file)>();
        foreach(var file in new DirectoryInfo(root).EnumerateFiles("*.bak")){
            string stem=Path.GetFileNameWithoutExtension(file.Name);
            string stamp=Path.GetExtension(stem).TrimStart('.');
            string target=Path.GetFileNameWithoutExtension(stem);
            string extension=Path.GetExtension(target);
            bool legacy=(extension.Equals(".look",StringComparison.OrdinalIgnoreCase)||extension.Equals(".face",StringComparison.OrdinalIgnoreCase))
                && Guid.TryParseExact(stamp,"N",out _);
            legacy|=target.Equals("Style.face",StringComparison.OrdinalIgnoreCase)&&
                DateTime.TryParseExact(stamp,"yyyyMMdd-HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
            if(legacy)backups.Add((target,file));
        }
        foreach(var group in backups.GroupBy(b=>b.target,StringComparer.OrdinalIgnoreCase))
            foreach(var backup in group.OrderByDescending(b=>b.file.LastWriteTimeUtc).ThenByDescending(b=>b.file.Name).Skip(2))
                backup.file.Delete();
    }
}
// ---- 1.5.13 menu tabs: what each tab lists for the character worn now. Pure (DryTest): rows are (label, id) and the
// script maps an id to its action. One list; switching a tab replaces it in place (no frame without a menu).
internal enum Who { Arthur, John, Charles, Sadie, OnlineMan, OnlineWoman, Hosea, Javier, Dutch, Abigail, Jack, OlderJack, Other }
internal sealed class MenuState {
    public Who Who=Who.Arthur;
    public bool OwnJohn;                       // John is the story character (epilogue): his own look, no Appear as
    public bool[] JohnSlots=new bool[6]; public int Slot=1;
    public bool[] CompanionSlots=new bool[4];
    public bool FaceCaptured, CompanionActive, CompanionAuto=true, CompanionBody, Auto=true;
    public bool[] Styles=new bool[4]; public int StyleSlot=1;
    public int Presets;
    public HashSet<int> EmptyPresets=new HashSet<int>();   // 0-based Co-op preset outfits with no clothes (John: 25-32 by default)
    public string Pad="RB+D-pad down";
    public string Foreign="Online";             // Charles/Sadie in clothes not their own: Online | Body | Off
    public bool Graphic;                       // 1.5.14: [Controls] Gui=Graphic (drawn panel) or List (Co-op's list)
    public bool OlderJackAvailable;
    public int Preset=-1;                      // 1.6.5: the worn Co-op preset (0-based), -1 unknown
    public bool ForeignLook;                   // 1.6.5: the worn character has Arthur's head on (saddlebag): "now" says so
    public int JackBeard;                      // 1.6.5: 0 none (young, default), 1 moustache, 2 lighter moustache (player_jack.ymt)
    public int JackHair;                       // 1.6.9: 0 short (teen, default), 1 long (adult pair)
}
internal static class MenuTabs {
    public static readonly string[] Names={"Character","Outfits","Hair","Settings"};
    public static readonly (Who who,string label,string model)[] Characters={
        (Who.Arthur,"Arthur","PLAYER_ZERO"),(Who.John,"John","PLAYER_THREE"),(Who.Charles,"Charles","CS_charlessmith"),
        (Who.Sadie,"Sadie","CS_mrsadler"),(Who.OnlineMan,"Online man","mp_male"),(Who.OnlineWoman,"Online woman","mp_female"),
        (Who.Hosea,"Hosea","CS_hoseamatthews"),(Who.Javier,"Javier","CS_javierescuella"),(Who.Dutch,"Dutch","CS_dutch"),
        (Who.Abigail,"Abigail","CS_abigailroberts"),   // 1.6.5: the epilogue boy Jack (CS_jackmarston_teen) is gone, Jack (~14) stays
        (Who.OlderJack,"Jack (~14)",Profile.OlderJackModelName)};
    static readonly Dictionary<uint,Who> CharacterModels=Characters.ToDictionary(c=>Profile.Joaat(c.model),c=>c.who);
    public static Who CharacterOf(uint model)=>CharacterModels.TryGetValue(model,out var who)?who:Who.Other;
    public static bool StoryPresetCharacter(Who who)=>who is Who.Hosea or Who.Javier or Who.Dutch or Who.Abigail or Who.OlderJack;
    public static bool ShowCharacter(Who who,bool olderJackAvailable)=>who!=Who.OlderJack||olderJackAvailable;
    // 1.6.5 Jack (~14): the 14 outfits of player_jack.ymt (JackMarston-1914 2.0) in file order. Only rancher_teen (13) has the
    // young head (cs_mp_seth, its own face shape and scale 0.97), short hair and no moustache: the mod page's young Jack in the
    // grey vest and rolled-up shirt (00-PM/img/jack-14-wzor.png). It is the default and listed first. The other 13 carry the
    // moustache mp_stache_mr1_lbt_009: JohnLook takes it off unless Hair > Jack picks one (JackBeards).
    public static readonly string[] JackOutfits={"Default","One eye","Elegant suit","Cattle rustler","Old poncho","Reyes rebels",
        "US Army","US law","Old duster","Legend","FBI","Rancher","Rancher teen","Legend east"};
    public static readonly string[] JackBeards={"clean shaven (young, default)","moustache","moustache, lighter"};
    public static readonly string[] JackHairs={"short (young, default)","long (adult)"};
    public static int ParseHair(string v)=>int.TryParse((v??"").Trim(),out int n)&&n>=0&&n<JackHairs.Length?n:0;
    public const int JackTeenPreset=12;
    public static List<int> JackOrder(int count,ISet<int> empty){
        var l=UsablePresets(count,empty);
        if(l.Remove(JackTeenPreset)) l.Insert(0,JackTeenPreset);
        return l;
    }
    public static string JackOutfitLabel(int i,int worn){
        string name=i<JackOutfits.Length?JackOutfits[i]:"Outfit";
        string label=i==JackTeenPreset?$"Outfit {i+1}: {name} (young, default)":$"Outfit {i+1}: {name}";
        return i==worn?label+" (now)":label;
    }
    public static int ParseBeard(string v)=>int.TryParse((v??"").Trim(),out int n)&&n>=0&&n<JackBeards.Length?n:0;
    public static readonly string[] PadMenus={"DpadDown","RBDown","Select","L3R3","No"};
    // 1.6.3: D-pad down alone also opens the game's radar menu (20 XII: the game slowed down). New ini files get RB+D-pad down;
    // an existing DpadDown is kept and only gets a hint in the log.
    public const string DefaultPad="RBDown";
    public static string PadHint(string setting)=>(setting??"").Trim().Equals("DpadDown",StringComparison.OrdinalIgnoreCase)
        ?"PadMenu=DpadDown also opens the game's radar menu (slowdown). RBDown (RB+D-pad down) is the new default: Settings > Controller shortcut, or [Controls] PadMenu=RBDown in JohnLook.ini":null;
    // 1.6.3 menu flag: another Co-op list seen open this long, still the same one, is treated as stuck and closed by the menu key.
    public const long StaleMenuMs=15000;
    public static bool StaleMenu(bool sameList,long openFor)=>sameList&&openFor>=StaleMenuMs;
    // Co-op's preset outfits worth listing: those not known to be empty (1812: John's 25-32 have no clothes).
    public static List<int> UsablePresets(int count,ISet<int> empty){ var l=new List<int>(); for(int i=0;i<count;i++) if(empty==null||!empty.Contains(i)) l.Add(i); return l; }
    public static readonly int[] JohnEmptyDefault={24,25,26,27,28,29,30,31};
    public static HashSet<int> ParseList(string v){ var h=new HashSet<int>(); foreach(var p in (v??"").Split(new[]{',',' '},StringSplitOptions.RemoveEmptyEntries)) if(int.TryParse(p,out int n)&&n>=1&&n<=200) h.Add(n-1); return h; }
    public static string FormatList(IEnumerable<int> s)=>string.Join(",",s.OrderBy(i=>i).Select(i=>(i+1).ToString()));
    public static string Header(int tab)=>string.Join("  ",Names.Select((n,i)=>i==tab?"["+n+"]":n));
    public static int Step(int tab,int by)=>(tab+by%Names.Length+Names.Length)%Names.Length;
    static string Companion(Who w)=>w==Who.OnlineMan||w==Who.Charles?"Charles":"Sadie";

    public static List<(string label,string id)> Rows(int tab,MenuState s){
        var r=new List<(string,string)>();
        bool john=s.Who==Who.John;
        switch(tab){
        case 0:
            foreach(var c in Characters)
                if(ShowCharacter(c.who,s.OlderJackAvailable))
                    r.Add(($"Play as {c.label}{(c.who==s.Who?(s.ForeignLook&&c.who!=Who.Arthur?" (now, in Arthur's clothes: select to fix)":" (now)"):"")}","play:"+c.model));
            if(s.Who==Who.OnlineMan||s.Who==Who.OnlineWoman){
                string n=Companion(s.Who);
                if(!s.FaceCaptured) r.Add(($"Be {n}: face not captured yet (Play as {n}, Outfits > Capture face)","note"));
                else r.Add((s.CompanionActive?$"Be {n}: on (apply again)":$"Be {n}","be:on"));
                if(s.CompanionActive) r.Add(($"Stop being {n}","be:off"));
            }
            break;
        case 1:
            if(john){
                for(int i=1;i<=5;i++){
                    string sel=i==s.Slot?" (selected)":"";
                    r.Add(s.JohnSlots[i]?($"Wear outfit {i}{sel}","wear:"+i):($"Outfit {i}{sel} is empty","slot:"+i));
                }
                r.Add(($"Save current outfit to slot {s.Slot}","save"));
                r.Add(("Undo outfit change","undo"));
                r.Add(("Restore John's face","face"));
                foreach(int i in UsablePresets(s.Presets,s.EmptyPresets)) r.Add(($"Story outfit {i+1} of {s.Presets}","preset:"+i));
            } else if(s.Who==Who.Charles||s.Who==Who.Sadie){
                string n=s.Who==Who.Charles?"Charles":"Sadie";
                r.Add(($"Capture {n}'s face (for Online clothes)","capture"));
                for(int i=1;i<=3;i++){
                    r.Add(s.CompanionSlots[i]?($"Wear {n} outfit {i}","cwear:"+i):($"{n} outfit {i} is empty","note"));
                    r.Add(($"Save current outfit to {n} {i}","csave:"+i));
                }
            } else if(s.Who==Who.OnlineMan||s.Who==Who.OnlineWoman){
                r.Add(("Online clothes: F10 > Character, piece by piece","note"));
            } else if(s.Who==Who.OlderJack&&s.Presets>0){
                foreach(int i in JackOrder(s.Presets,s.EmptyPresets)) r.Add((JackOutfitLabel(i,s.Preset),"preset:"+i));
            } else if(UsablePresets(s.Presets,s.EmptyPresets).Count>0){
                foreach(int i in UsablePresets(s.Presets,s.EmptyPresets)) r.Add(($"Outfit {i+1} of {s.Presets}","preset:"+i));
            } else r.Add((s.Who==Who.Arthur?"Arthur dresses at the camp wardrobe":"No outfits for this character","note"));
            break;
        case 2:
            if(s.Who==Who.OlderJack){
                for(int i=0;i<JackHairs.Length;i++) r.Add(($"Jack hair: {JackHairs[i]}{(i==s.JackHair?" (now)":"")}","jhair:"+i));
                for(int i=0;i<JackBeards.Length;i++) r.Add(($"Jack: {JackBeards[i]}{(i==s.JackBeard?" (now)":"")}","jbeard:"+i));
                break;
            }
            if(!john){ r.Add(("Hair & beard styles are John's (Play as John)","note")); break; }
            for(int i=1;i<=3;i++){
                string mark=i==s.StyleSlot?" (selected)":"";
                r.Add(s.Styles[i]?($"Use hair & beard style {i}{mark}","style:"+i):($"Hair & beard style {i}{mark} is empty","styleslot:"+i));
            }
            r.Add(($"Save current hair & beard to style {s.StyleSlot}","stylesave"));
            r.Add(("Default hair & beard (story template)","styledefault"));
            break;
        default:
            r.Add(($"Automatic face repair (John): {(s.Auto?"On":"Off")}","auto"));
            r.Add(($"Automatic companion face (Online): {(s.CompanionAuto?"On":"Off")}","cauto"));
            r.Add(($"Companion skin on the Online body: {(s.CompanionBody?"On":"Off")} (Sadie; Charles always has his)","cskin"));
            r.Add(($"Controller shortcut: {s.Pad}","pad"));
            r.Add(($"Charles/Sadie in Arthur's clothes: {ForeignLabel(s.Foreign)}","foreign"));
            r.Add(($"Menu style: {(s.Graphic?"Graphic":"List")}","gui"));
            break;
        }
        return r;
    }
    public static string Hint(int tab,MenuState s)=>tab switch{
        0=>"Uses Co-op Appear as (F10 > Character). B/Esc closes.",
        1=>s.Who==Who.John?"Slots 1 and 2 are protected while playing co-op. B/Esc closes."
          :s.Who==Who.Charles||s.Who==Who.Sadie?"Change clothes with F10 > Appear as outfits, then save. B/Esc closes."
          :"B/Esc closes.",
        2=>s.Who==Who.John?"Stand on foot as John. B/Esc closes.":s.Who==Who.OlderJack?"Goes on every Jack outfit. B/Esc closes.":"B/Esc closes.",
        _=>"Saved for this session; the controller shortcut and the menu style are saved to JohnLook.ini. B/Esc closes."};
    public static string NextPad(string current){
        int i=Array.FindIndex(PadMenus,p=>p.Equals(current,StringComparison.OrdinalIgnoreCase));
        return PadMenus[(i+1)%PadMenus.Length];
    }
    public static readonly string[] ForeignModes={"Online","Body","Off"};
    public static string ForeignLabel(string v)=>v switch{"Body"=>"their own body back","Off"=>"Co-op outfit",_=>"Online body, their face"};
    public static string NextForeign(string v)=>ForeignModes[(Array.IndexOf(ForeignModes,v)+1)%ForeignModes.Length];
    public static string PadLabel(string v)=>v.ToLowerInvariant() switch{"rbdown"=>"RB+D-pad down","select"=>"View/Select","l3r3"=>"L3+R3","no"=>"Off",_=>"D-pad down"};
}
// ---- 1.5.14 graphic menu ([Controls] Gui=Graphic): layout and navigation, pure (DryTest). The rows are MenuTabs.Rows,
// the same as the list's; the panel only draws them differently and stays open across actions (nothing to reopen).
internal enum GuiCmd { Up, Down, TabLeft, TabRight }
internal static class GuiModel {
    public const int Visible=9;                // rows on screen; the list scrolls past that
    public static readonly string[] Tiles=MenuTabs.Characters.Select(c=>c.who switch {
        Who.OnlineMan=>"Man", Who.OnlineWoman=>"Woman", Who.OlderJack=>"Jack ~14", _=>c.label
    }).ToArray();
    public static bool ParseGraphic(string v)=>(v??"").Split(new[]{";","#","//"},StringSplitOptions.None)[0].Trim().Equals("Graphic",StringComparison.OrdinalIgnoreCase);
    public static int Tile(Who w)=>Array.FindIndex(MenuTabs.Characters,c=>c.who==w);
    // One step of the panel: Up/Down wrap in the tab, LB/RB change the tab and go to its first row.
    public static (int tab,int sel) Step(int tab,int sel,int count,GuiCmd c)=>c switch{
        GuiCmd.Up=>(tab,count<=0?0:(sel-1+count)%count),
        GuiCmd.Down=>(tab,count<=0?0:(sel+1)%count),
        GuiCmd.TabLeft=>(MenuTabs.Step(tab,-1),0),
        _=>(MenuTabs.Step(tab,1),0)};
    // The first row on screen: the selection kept in the middle where it can be.
    public static int First(int sel,int count,int visible=Visible)=>Math.Max(0,Math.Min(sel-visible/2,count-visible));
    // A row's label as the panel shows it: the text on the left, a short status on the right.
    public static (string text,string tag) Split(int tab,string label){
        string text=label??"", tag="";
        void Add(string t){ tag=tag.Length==0?t:tag+", "+t; }
        if(text.EndsWith(" is empty")){ text=text.Substring(0,text.Length-9); Add("empty"); }
        if(text.Contains(" (selected)")){ text=text.Replace(" (selected)",""); tag=tag.Length==0?"selected":"selected, "+tag; }
        if(text.EndsWith(" (now)")){ text=text.Substring(0,text.Length-6); Add("now"); }
        if(tab==3){
            int c=text.LastIndexOf(": ");
            if(c>0){
                string value=text.Substring(c+2), extra="";
                int p=value.IndexOf(" (");
                if(p>0){ extra=value.Substring(p); value=value.Substring(0,p); }
                text=text.Substring(0,c)+extra; Add(value);
            }
        }
        return (text,tag);
    }
    // Which saved file a row is about, for the preview line: ("john"|"style"|"companion", slot) or (null, 0).
    public static (string kind,int n) PreviewOf(string id){
        int c=(id??"").IndexOf(':');
        string k=c<0?id:id.Substring(0,c);
        int n=c>=0&&int.TryParse(id.Substring(c+1),out int v)?v:0;
        return k switch{"wear" or "slot"=>("john",n),"style" or "styleslot"=>("style",n),"cwear" or "csave"=>("companion",n),_=>(null,0)};
    }
    // A label cut to the row's width (the game's text runs past the panel otherwise); the preview line has it whole.
    public static string Fit(string text,int max)=>text==null||text.Length<=max?text??"":text.Substring(0,Math.Max(0,max-3)).TrimEnd()+"...";
    public static List<string> Wrap(string text,int width){
        var lines=new List<string>(); var line="";
        foreach(var w in (text??"").Split(' ')){
            if(line.Length>0&&line.Length+1+w.Length>width){ lines.Add(line); line=""; }
            line=line.Length==0?w:line+" "+w;
        }
        if(line.Length>0) lines.Add(line);
        return lines;
    }
}
internal sealed class CoopContract {
    const BindingFlags StaticMembers=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static CoopContract loaded;
    public static CoopContract Current=>loaded??=new CoopContract(typeof(RDR2Coop.Mod.CoopScript).Assembly);
    readonly Dictionary<(string type,string name),MemberInfo> members=new();
    public readonly List<string> Missing=new();
    public readonly string Version;

    public CoopContract(Assembly assembly){
        Version=assembly.GetName().Version?.ToString()??"unknown version";
        var types=new Dictionary<string,Type>();
        Type Find(string name){
            if(!types.TryGetValue(name,out var type))
                types[name]=type=assembly.GetType("RDR2Coop.Mod."+name);
            return type;
        }
        void Add(string type,string name,MemberInfo member,bool required){
            if(member!=null)members.Add((type,name),member);
            else if(required)Missing.Add(type+"."+name);
        }
        void Prop(string type,string name,Type value,bool writable=false,bool required=true){
            var property=Find(type)?.GetProperty(name,StaticMembers);
            Add(type,name,property?.GetMethod!=null&&property.PropertyType==value&&(!writable||property.SetMethod!=null)?property:null,required);
        }
        void Method(string type,string name,Type result,bool required,params Type[] args){
            var method=Find(type)?.GetMethod(name,StaticMembers,null,args,null);
            Add(type,name,method?.ReturnType==result?method:null,required);
        }
        void Field(string type,string name,Type value,bool required=true){
            var field=Find(type)?.GetField(name,StaticMembers);
            Add(type,name,field?.FieldType==value?field:null,required);
        }
        Prop("SelfLook","Swapped",typeof(bool));
        Prop("SelfLook","RealStoryModel",typeof(uint));
        Prop("SelfLook","OutfitCount",typeof(int));
        Prop("SelfLook","ForeignTakenOver",typeof(bool),writable:true,required:false);
        Prop("MissionProbe","InMissionScene",typeof(bool));
        Prop("MissionProbe","StoryMission",typeof(bool));
        Prop("Activities","Busy",typeof(bool));
        Prop("OnlineWardrobe","NeedsRestart",typeof(bool));
        Prop("SettingsTab","AppearAs",typeof(string));
        Prop("PickList","IsOpen",typeof(bool));
        Prop("PickList","Current",Find("PickList"));
        Field("SelfLook","_outfit",typeof(int));
        Field("SelfLook","_ownLook",typeof(Appearance));
        Field("Peds","Ours",typeof(HashSet<int>),false);
        Field("SlowMo","_deadEyeOff",typeof(bool),false);   // 1.6.6: Co-op switched Dead Eye off on purpose (slow motion rule)
        Method("SelfLook","Want",typeof(void),true,typeof(uint));
        Method("SelfLook","Redress",typeof(void),true);
        Method("Looks","Capture",typeof(Appearance),true,typeof(int));
        Method("Looks","Apply",typeof(void),true,typeof(int),typeof(Appearance));
        Method("SettingsTab","SaveAppear",typeof(void),true,typeof(string),typeof(bool));
        Method("SettingsTab","Save",typeof(bool),true,typeof(string),typeof(string),typeof(string));
        Method("PickList","Close",typeof(void),false);
        Method("PickList","Open",typeof(void),true,typeof(string),typeof(IList<(string,Action)>),typeof(Action),typeof(string),typeof(int),typeof(Action<int>),typeof(int));
        var color=typeof(System.Drawing.Color);
        Method("Ui","Box",typeof(void),true,typeof(float),typeof(float),typeof(float),typeof(float),color);
        Method("Ui","TextAt",typeof(void),true,typeof(string),typeof(float),typeof(float),typeof(float),color,typeof(string));
        Method("Ui","Centered",typeof(void),false,typeof(bool));
        Method("Ui","Sprite",typeof(bool),false,typeof(string),typeof(string),typeof(float),typeof(float),typeof(float),typeof(float),color);
    }
    public T Find<T>(string type,string name,bool required=true) where T:MemberInfo{
        if(members.TryGetValue((type,name),out var found))return (T)found;
        if(!required)return null;
        throw new MissingMemberException("Incompatible Co-op "+Version,type+"."+name);
    }
}
// Co-op's own screen drawing (RDR2Coop.Mod.Ui: text kept alive in unmanaged memory, so it doesn't flicker; the 16:9 grid
// on wide screens), found once by reflection. Missing members: Ready stays false and the menu stays a list.
internal static class CoopUi {
    static MethodInfo box, text, centered, sprite;
    public static bool Ready { get; private set; }
    public static string Bind(){
        if(Ready) return null;
        try{
            var api=CoopContract.Current;
            box=api.Find<MethodInfo>("Ui","Box");
            text=api.Find<MethodInfo>("Ui","TextAt");
            centered=api.Find<MethodInfo>("Ui","Centered",false);
            sprite=api.Find<MethodInfo>("Ui","Sprite",false);
            Ready=true; return null;
        }catch(Exception ex){ return ex.GetBaseException().Message; }
    }
    public static void Box(float x,float y,float w,float h,System.Drawing.Color c)=>box.Invoke(null,new object[]{x,y,w,h,c});
    public static void Text(string s,float x,float y,float scale,System.Drawing.Color c,string font=null)=>text.Invoke(null,new object[]{s,x,y,scale,c,font});
    public static void Centered(bool on){ centered?.Invoke(null,new object[]{on}); }
    public static bool Sprite(string dict,string name,float x,float y,float w,float h,System.Drawing.Color c)=>sprite!=null&&(bool)sprite.Invoke(null,new object[]{dict,name,x,y,w,h,c});
}
public sealed class JohnLook : Script {
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RDR2-Piec","JohnLook");
    readonly Keys menuKey, altMenuKey;
    bool padMenu;
    bool menuHeld;
    Action pendingMenuAction;
    int slot=1;
    bool advanceHeld,backHeld;
    string LookPath=>Path.Combine(Root,slot==1?"John.look":$"John-{slot}.look");
    void NextSlot(int delta) {
        slot=1+((slot-1+delta+5)%5);
        string state="pusty";
        try {
            if(File.Exists(LookPath)) state="ID "+Profile.Read(LookPath).Signature().ToString("X8");
        } catch(Exception ex) when(Recoverable(ex)) { state="blad odczytu"; Log("Slot read error "+ex); }
        Say($"Stroj {slot}/5, {state}");
    }
    string undo;
    int undoPed;
    bool held;
    long verifyAt, lastAction=-5000;
    int verifyPed;
    uint verifySig;
    // Keep co-op types out of field metadata: this script can load before RDR2Coop.
    object verifyLook;
    public JohnLook() {
        (menuKey,altMenuKey,padMenu)=ReadControls();
        KeyDown+=Down;
        KeyUp+=(s,e)=>{
            if(e.KeyCode==menuKey||e.KeyCode==altMenuKey) menuHeld=false;
            if(e.KeyCode==Keys.F8) held=false;
            if(e.KeyCode==Keys.PageDown) advanceHeld=false;
            if(e.KeyCode==Keys.PageUp) backHeld=false;
        };
        Tick+=Verify;
        Tick+=RunMenuAction;
        Tick+=WheelTick;
        Tick+=AutoTick;
        Tick+=JackScaleTick;
        Tick+=CompanionTick;
        Tick+=ForeignTick;
        Tick+=WeaponTick;          // 1.6.5
        Tick+=CompanionScaleTick;  // 1.6.5
        Tick+=AbilityTick;         // 1.6.6
        if(PerCharacterWalkEnabled) Tick+=CharacterWalkTick;
        Tick+=PresetCheckTick;
        repairOnHorse=!ReadIni("Repair","OnHorse","Yes").StartsWith("n",StringComparison.OrdinalIgnoreCase);
        foreignMode=ReadIni("Companion","Foreign","Online");
        Tick+=PadTick;   // checks padMenu: the Settings tab can turn it on
        Tick+=TabTick;
        Tick+=GuiTick;   // 1.5.14 graphic panel: draws and reads the pad only while it is open
        Profile.Trace=Log;
        Log($"JohnLook 1.6.10 preview / gui={(gui?"Graphic":"List")} / menu={menuKey} alt={altMenuKey} pad={(padMenu?padName:"off")} / Ctrl+PageDown or Ctrl+PageUp / Ctrl+F8 capture, Shift+F8 apply, Ctrl+Shift+F8 undo");
        CheckCoopContract(Environment.TickCount64);
        try { Profile.TrimLegacyBackups(Root); }
        catch(Exception ex) when(Recoverable(ex)){ Log("Backup cleanup: "+ex.GetBaseException().Message); }
        FirstRunStyle();
    }
    // A shipped or user-made Start.face becomes the active hair and beard style once; clothes are never touched here.
    static void FirstRunStyle() {
        string done=Path.Combine(Root,"style-start.done");
        try {
            if(File.Exists(done) || File.Exists(StylePath) || !File.Exists(StartFacePath)) return;
            var start=Profile.Read(StartFacePath);
            CheckFace(start);
            Profile.Save(StylePath,start);
            File.WriteAllText(done,DateTime.Now.ToString("s"));
            Log($"First run: start style ID={start.Signature():X8}");
        } catch(Exception ex) when(Recoverable(ex)) { Log("Start style skipped: "+ex.GetBaseException().Message); }
    }
    // [Controls] Keybind (default Scroll Lock), AltKeybind (default F8, for keyboards without Scroll Lock;
    // "None" turns it off) and PadMenu (controller buttons held ~1 s; RB+D-pad down by default since 1.6.3).
    static (Keys main,Keys alt,bool pad) ReadControls() {
        string path=Path.Combine(Root,"JohnLook.ini");
        Keys main=Keys.Scroll, alt=Keys.F8; bool pad=SetPadCombo(MenuTabs.DefaultPad);
        try {
            Directory.CreateDirectory(Root);
            if(!File.Exists(path)){
                using var stream=new FileStream(path,FileMode.CreateNew);
                using var writer=new StreamWriter(stream);
                writer.WriteLine("[Controls]");
                writer.WriteLine("Keybind=ScrollLock");
                writer.WriteLine("AltKeybind=F8      ; second menu key for laptops without Scroll Lock, None = off");
                writer.WriteLine("PadMenu="+MenuTabs.DefaultPad+"     ; controller, hold ~1 s: RBDown (RB+D-pad down), DpadDown (also the game's radar menu), Select, L3R3, No");
                writer.WriteLine("Gui="+GuiNote(false));
                Log("New JohnLook.ini: controller menu RB+D-pad down");
                return (main,alt,pad);
            }
            bool controls=false;
            foreach(string raw in File.ReadLines(path)){
                string line=raw.Trim();
                if(line.StartsWith("[") && line.EndsWith("]")){
                    controls=line.Equals("[Controls]",StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                int equals=line.IndexOf('=');
                if(!controls || equals<0)continue;
                string name=line.Substring(0,equals).Trim();
                string value=line.Substring(equals+1).Split(new[]{";","#","//"},StringSplitOptions.None)[0].Trim();
                if(name.Equals("Keybind",StringComparison.OrdinalIgnoreCase)) main=ParseKey(value,Keys.Scroll,"Keybind");
                else if(name.Equals("AltKeybind",StringComparison.OrdinalIgnoreCase)) alt=ParseKey(value,Keys.F8,"AltKeybind");
                else if(name.Equals("PadMenu",StringComparison.OrdinalIgnoreCase)){
                    pad=SetPadCombo(value);
                    if(MenuTabs.PadHint(value) is string hint) Log(hint);   // the user's choice stays as it is
                }
                else if(name.Equals("Gui",StringComparison.OrdinalIgnoreCase)) gui=GuiModel.ParseGraphic(value);
            }
        } catch(Exception ex) when(Recoverable(ex)){
            Log("Menu configuration could not be read: "+ex.GetBaseException().Message);
        }
        if(alt==main) alt=Keys.None;
        return (main,alt,pad);
    }
    internal static Keys ParseKey(string value,Keys fallback,string name) {
        if(value.Equals("ScrollLock",StringComparison.OrdinalIgnoreCase))return Keys.Scroll;
        if(value.Equals("None",StringComparison.OrdinalIgnoreCase)||value.Equals("Off",StringComparison.OrdinalIgnoreCase))return Keys.None;
        if(value.Length>0 && char.IsLetter(value[0]) &&
           Enum.TryParse<Keys>(value,true,out var key) && Enum.IsDefined(typeof(Keys),key) && key!=Keys.None)return key;
        Log($"Invalid [Controls] {name}={value}; using {fallback}.");
        return fallback;
    }

    // Controller: the chosen buttons held ~1 s open the menu once per hold. Raw front-end inputs, so it works on foot and
    // on horseback. 1.5.9 used L3+R3 (the test: that is also Eagle Eye, and on a horse they are other inputs).
    const uint FrontendDown=0x05CA7C52, FrontendRB=0x17BEC168, FrontendSelect=0x171910DC, FrontendLS=0x43CDA5B0, FrontendRS=0x7DA48D2A;
    // In play the D-pad reads as the game's own inputs, not the front-end ones (1812c: D-pad down never arrived).
    const uint RevealHud=0xCF8A4ECA, SelectRadarMode=0x0F39B3D4, ExpandRadar=0xCF0B11DE, PadDuck=0xDB096B85, PadLookBehind=0x9959A6F0;
    static readonly uint[] DownAny={FrontendDown,RevealHud,SelectRadarMode,ExpandRadar};
    // 1.6.5: RB in play is the game's Cover (on foot) or horse cover input; the front-end RB never arrives there (20 XII test).
    const uint PadCover=0xDE794E3E, HorseCoverTransition=0x2996DD15;
    static readonly uint[] RBAny={FrontendRB,PadCover,HorseCoverTransition};
    static uint[][] padCombo={RBAny,DownAny};   // every group held; any input of a group counts (default RBDown)
    static string padName="RB+D-pad down";
    static bool SetPadCombo(string v) {
        switch(v.Trim().ToLowerInvariant()){
            case "no": case "off": case "0": case "false": return false;
            case "l3r3": padCombo=new[]{new[]{FrontendLS,PadDuck},new[]{FrontendRS,PadLookBehind}}; padName="L3+R3"; padSetting="L3R3"; padMask=XL3|XR3; return true;
            case "rbdown": padCombo=new[]{RBAny,DownAny}; padName="RB+D-pad down"; padSetting="RBDown"; padMask=XRB|XDown; return true;
            case "select": padCombo=new[]{new[]{FrontendSelect}}; padName="View/Select"; padSetting="Select"; padMask=XBack; return true;
            default: padCombo=new[]{DownAny}; padName="D-pad down"; padSetting="DpadDown"; padMask=XDown; return true;   // Yes, DpadDown, anything else
        }
    }
    long padSince; bool padFired;
    static bool PadHeld(uint input) => PAD.IS_CONTROL_PRESSED(0,input) || PAD.IS_DISABLED_CONTROL_PRESSED(0,input);
    // 1.6.5 (20 XII: neither D-pad down nor RB+down opened the menu, F8 did, and the log never saw the buttons): the pad is
    // also read straight from XInput (Xbox pads, and Steam Input / DS4Windows, which present one), whatever the game maps.
    [StructLayout(LayoutKind.Sequential)]
    struct XInputState { public uint Packet; public ushort Buttons; public byte LeftTrigger, RightTrigger; public short LX, LY, RX, RY; }
    [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")] static extern uint XInputGetState14(uint user,out XInputState state);
    [DllImport("xinput9_1_0.dll",EntryPoint="XInputGetState")] static extern uint XInputGetState910(uint user,out XInputState state);
    internal const ushort XDown=0x0002, XBack=0x0020, XL3=0x0040, XR3=0x0080, XRB=0x0200;
    static ushort padMask=XRB|XDown;
    static int xinput;   // 0 not tried, 1 xinput1_4, 2 xinput9_1_0, -1 none
    static long xinputScanAt; static int xinputPads; static bool xinputSaid, padButtonsSaid;
    internal static bool PadComboHeld(ushort buttons,ushort mask)=>mask!=0&&(buttons&mask)==mask;
    static ushort XButtons(){
        if(xinput<0)return 0;
        long now=Environment.TickCount64;
        bool scan=now>=xinputScanAt;   // pads that are not connected are asked again only every 3 s (the call is slow for them)
        if(scan)xinputScanAt=now+3000;
        ushort all=0; int pads=0;
        for(uint user=0;user<4;user++){
            if(!scan&&(xinputPads&(1<<(int)user))==0)continue;
            uint r;
            XInputState s;
            try{
                if(xinput==0){
                    try{ r=XInputGetState14(user,out s); xinput=1; }
                    catch(DllNotFoundException){ r=XInputGetState910(user,out s); xinput=2; }
                }else r=xinput==1?XInputGetState14(user,out s):XInputGetState910(user,out s);
            }catch(Exception ex) when(ex is DllNotFoundException||ex is EntryPointNotFoundException){
                xinput=-1; Log("Controller: no XInput on this PC ("+ex.GetType().Name+"); the game's inputs only"); return 0;
            }
            if(r!=0)continue;
            pads|=1<<(int)user; all|=s.Buttons;
        }
        if(scan){
            if(pads!=xinputPads||!xinputSaid) Log(pads==0?"Controller: no XInput pad connected (the game's inputs are still read)":$"Controller: XInput pad(s) {pads:X1} connected ({(xinput==1?"xinput1_4":"xinput9_1_0")})");
            xinputSaid=true; xinputPads=pads;
        }else xinputPads|=pads;
        return all;
    }
    void PadTick(object sender,EventArgs e) {
        try {
            ushort buttons=padMenu?XButtons():(ushort)0;
            bool viaXInput=PadComboHeld(buttons,padMask);
            bool viaGame=!PAD.IS_USING_KEYBOARD_AND_MOUSE(0)&&padCombo.All(g=>g.Any(PadHeld));
            if(padMenu&&!padButtonsSaid&&(buttons&padMask)!=0){ padButtonsSaid=true; Log($"Controller: menu button seen via XInput (buttons {buttons:X4}, the menu needs {padMask:X4} held ~1 s)"); }
            if(!padMenu || !(viaXInput||viaGame)) { padSince=0; padFired=false; return; }
            if(guiOpen) { padSince=0; padFired=true; return; }   // D-pad down held to scroll the panel must not reopen it
            long now=Environment.TickCount64;
            if(padSince==0) padSince=now;
            if(padFired || now-padSince<1000) return;
            padFired=true;
            Log($"Menu requested with controller {padName} ({(viaXInput?"XInput":"game input")})");
            OpenMenu();
        } catch(Exception ex) when(Recoverable(ex)) { padMenu=false; Log("Controller menu disabled: "+ex.GetBaseException().Message); }
    }

    // Co-op's PickList closes before running a row. JohnLook opens the next list in the same call (no frame without a
    // menu: the 1.5.9 test saw it flicker), and refreshes it in place after a queued action, until B/Esc.
    int reopenRow=-1, styleSlot=1;
    object ourList;
    Action Keep(int row,Action act)=>()=>{act();OpenMenu(row);if(pendingMenuAction!=null)reopenRow=row;};
    object CurrentList()=>CoopContract.Current.Find<PropertyInfo>("PickList","Current").GetValue(null);

    void OpenMenu(int start=0,bool refresh=false) {
        try {
            string blockedBy=null;
            if(HUD.IS_PAUSE_MENU_ACTIVE())blockedBy="pause menu";
            else if(CAM.IS_SCREEN_FADED_OUT()||CAM.IS_SCREEN_FADING_OUT())blockedBy="screen transition";
            else if(Status<bool>("MissionProbe","InMissionScene"))blockedBy="mission scene";
            else if(!CAM.IS_GAMEPLAY_CAM_RENDERING())blockedBy="camera outside gameplay";
            if(blockedBy!=null){
                Log("Menu key received during "+blockedBy);
                return;
            }
            if(!(refresh&&ourList!=null&&ReferenceEquals(CurrentList(),ourList))&&Status<bool>("PickList","IsOpen")&&!MenuMayOpen(refresh))
                return;
            blockingList=null;
            if(gui){
                string why=CoopUi.Bind();
                if(why==null){ OpenGui(start); return; }
                gui=false; Say("Graphic menu unavailable, using the list ("+why+")");   // this session only; the ini keeps the choice
            }
            var rows=new List<(string,Action)>();
            var state=ReadState();
            foreach(var (label,id) in MenuTabs.Rows(tab,state)){ int row=rows.Count; var act=RowAction(id,state); rows.Add((label,act==null?(Action)(()=>OpenMenu(row,true)):Keep(row,act))); }
            string pad=PAD.IS_USING_KEYBOARD_AND_MOUSE(0)?"Q/E or Left/Right":"LB/RB";
            CoopMethod("PickList","Open").Invoke(null,
                new object[]{"JohnLook   "+MenuTabs.Header(tab),rows,(Action)(()=>reopenRow=-1),pad+": tabs. "+MenuTabs.Hint(tab,state),0,null,Math.Max(0,Math.Min(start,rows.Count-1))});
            ourList=CurrentList();
            if(!refresh)Log($"Menu opened ({MenuTabs.Names[tab]}, {state.Who})");
        } catch(Exception ex) when(Recoverable(ex)){
            Say("Menu unavailable: "+ex.GetBaseException().Message);
        }
    }

    // 1.6.3: a Co-op list is open (20 XII: every menu key after the first said "another Co-op menu was open").
    // Ours: the menu key closes it (a toggle, also when Co-op stopped drawing it). Another one: named in the log; when the same
    // list is still open StaleMenuMs after it was first seen, the next menu key closes it and opens JohnLook.
    object blockingList; long blockingSince;
    static string ListTitle(object list){
        try{ return list?.GetType().GetField("_title",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(list) as string??"?"; }
        catch(Exception ex) when(Recoverable(ex)){ return "?"; }
    }
    static bool CloseCoopList(){
        var close=CoopContract.Current.Find<MethodInfo>("PickList","Close",false);
        if(close==null) return false;
        close.Invoke(null,null);
        return true;
    }
    bool MenuMayOpen(bool refresh){
        if(refresh) return false;   // a refresh never replaces someone else's list
        var current=CurrentList();
        long now=Environment.TickCount64;
        if(current!=null&&ReferenceEquals(current,ourList)){
            bool closed=CloseCoopList();
            ourList=null; reopenRow=-1;
            Log(closed?"Menu closed (menu key pressed again)":"Menu key pressed again: this Co-op cannot close the list (B/Esc closes it)");
            return false;
        }
        if(current==null){ blockingList=null; Log("Menu key received while a Co-op text prompt is open (finish or cancel it)"); return false; }
        bool same=ReferenceEquals(current,blockingList);
        if(!same){ blockingList=current; blockingSince=now; }
        long age=now-blockingSince;
        string title=ListTitle(current);
        if(!MenuTabs.StaleMenu(same,age)){
            Log($"Menu key received while another Co-op menu was open: '{title}' (seen {age/1000} s; closed by the menu key after {MenuTabs.StaleMenuMs/1000} s)");
            Say($"Another Co-op menu is open ({title}). B/Esc closes it");
            return false;
        }
        if(!CloseCoopList()){ Log($"Stuck Co-op menu '{title}' ({age/1000} s): this Co-op has no PickList.Close"); return false; }
        Log($"Stuck Co-op menu '{title}' closed after {age/1000} s; opening JohnLook");
        blockingList=null;
        return true;
    }

    // ---- tabs (1.5.13) ----
    int tab;
    static string padSetting=MenuTabs.DefaultPad;
    MenuState ReadState(){
        var s=new MenuState{JackHair=jackHair,JackBeard=jackBeard,Foreign=foreignMode,Slot=slot,StyleSlot=styleSlot,Auto=auto,CompanionAuto=companionAuto,CompanionBody=companionBody,Pad=MenuTabs.PadLabel(padMenu?padSetting:"No"),Graphic=gui};
        int p=PLAYER.PLAYER_PED_ID();
        uint m=p!=0&&ENTITY.DOES_ENTITY_EXIST(p)?ENTITY.GET_ENTITY_MODEL(p):0;
        bool swapped=Status<bool>("SelfLook","Swapped");
        s.Who=MenuTabs.CharacterOf(m);
        s.OlderJackAvailable=IsOlderJackAvailable();
        s.OwnJohn=!swapped&&m==Profile.John;
        for(int i=1;i<=5;i++)s.JohnSlots[i]=File.Exists(Path.Combine(Root,i==1?"John.look":$"John-{i}.look"));
        for(int i=1;i<=3;i++)s.Styles[i]=File.Exists(StyleSlotPath(i));
        if(s.Who==Who.Charles||s.Who==Who.Sadie) for(int i=1;i<=3;i++)s.CompanionSlots[i]=File.Exists(CompanionPath(m,i));
        if(s.Who==Who.OnlineMan||s.Who==Who.OnlineWoman){
            s.FaceCaptured=File.Exists(CompanionFacePath(Profile.CompanionFor(m)));
            s.CompanionActive=File.Exists(ActivePath(m));
        }
        s.EmptyPresets=EmptyPresetsFor(m);
        if(swapped&&(s.Who is Who.Arthur or Who.John or Who.Other||MenuTabs.StoryPresetCharacter(s.Who))){
            try{ s.Presets=Status<int>("SelfLook","OutfitCount"); }
            catch(Exception ex) when(Recoverable(ex)){ Log("Outfit count: "+ex.GetBaseException().Message); }
        }
        // 1.6.5: what is really worn, for "(now)": the preset, and Arthur's head on someone else (saddlebag clothes)
        try{
            if(swapped&&s.Who!=Who.Other) s.Preset=CoopOutfit();
            if(p!=0&&m!=0&&m!=Profile.Arthur&&s.Who!=Who.Other){ var (look,cats)=CaptureCats(p); s.ForeignLook=ArthurHead(HeadOf(look,cats)); }
        }catch(Exception ex) when(Recoverable(ex)){ Log("Menu state: "+ex.GetBaseException().Message); }
        return s;
    }
    // null = a label only (the list stays as it is)
    Action RowAction(string id,MenuState s){
        string arg=id.Contains(':')?id.Substring(id.IndexOf(':')+1):"";
        int n=int.TryParse(arg,out int v)?v:0;
        uint worn=ENTITY.GET_ENTITY_MODEL(PLAYER.PLAYER_PED_ID());
        switch(id.Split(':')[0]){
            case "play": return ()=>pendingMenuAction=()=>PlayAs(arg);
            case "be": return ()=>pendingMenuAction=()=>BeCompanion(worn,arg=="on");
            case "wear": return ()=>QueueOutfit(n);
            case "slot": return ()=>slot=n;
            case "save": return ()=>pendingMenuAction=()=>RunOutfitAction(true,false);
            case "undo": return ()=>pendingMenuAction=()=>RunOutfitAction(false,true);
            case "face": return ()=>pendingMenuAction=()=>Special(true);
            case "capture": return ()=>pendingMenuAction=()=>CaptureCompanionFace(worn);
            case "cwear": return ()=>pendingMenuAction=()=>CompanionOutfit(worn,n,false);
            case "csave": return ()=>pendingMenuAction=()=>CompanionOutfit(worn,n,true);
            case "preset": return ()=>pendingMenuAction=()=>ChoosePreset(worn,n);
            case "style": return ()=>pendingMenuAction=()=>UseStyle(n);
            case "styleslot": return ()=>styleSlot=n;
            case "stylesave": return ()=>pendingMenuAction=()=>SaveStyle(styleSlot);
            case "styledefault": return ()=>pendingMenuAction=ClearStyle;
            case "auto": return ()=>pendingMenuAction=()=>Special(false);
            case "cauto": return ()=>companionAuto=!companionAuto;
            case "cskin": return ()=>pendingMenuAction=()=>{companionBody=!companionBody;uint o=ENTITY.GET_ENTITY_MODEL(PLAYER.PLAYER_PED_ID());if(Profile.CompanionFor(o)!=0&&File.Exists(ActivePath(o)))ApplyCompanion(true);};
            case "pad": return ()=>NextPadMenu();
            case "foreign": return ()=>{foreignMode=MenuTabs.NextForeign(foreignMode);SaveIni("Companion","Foreign",foreignMode);foreignBlocked=0;Log("Foreign clothes: "+foreignMode);};
            case "gui": return ()=>SetGui(!gui);
            case "jbeard": return ()=>pendingMenuAction=()=>SetJackBeard(n);
            case "jhair": return ()=>pendingMenuAction=()=>SetJackHair(n);
            default: return null;
        }
    }
    // Co-op Appear as, as F10 > Character > Appear as saves it. The story character itself is "own" (empty).
    static bool IsOlderJackAvailable()=>STREAMING.IS_MODEL_IN_CDIMAGE(Profile.OlderJack)&&STREAMING.IS_MODEL_A_PED(Profile.OlderJack);
    int savedJackPreset;
    long jackPresetUntil;
    void PlayAs(string model){
        try{
            uint story=Status<uint>("SelfLook","RealStoryModel");
            uint hash=Profile.Joaat(model);
            if(hash==Profile.OlderJack&&!IsOlderJackAvailable())
                throw new InvalidOperationException("Jack Marston - 1914 is required for Jack (~14)");
            if(MenuTabs.StoryPresetCharacter(MenuTabs.CharacterOf(hash))&&
               hash!=Profile.OlderJack&&
               (!STREAMING.IS_MODEL_IN_CDIMAGE(hash)||!STREAMING.IS_MODEL_VALID(hash)))
                throw new InvalidOperationException($"Model {model} is unavailable in this game");
            string value=hash==story?"":model;
            // 1.6.5: the character already chosen is never a dead row (20 XII: "Play as Jack 14 (now)" did nothing while
            // Arthur's saddlebag clothes were on): it puts the character and its own outfit back.
            if(value!=""&&WantedModel()==hash){ RepairCharacter(hash); return; }
            bool enteringOlderJack=hash==Profile.OlderJack&&WantedModel()!=hash;
            try{ CaptureSwitch(hash); }catch(Exception err) when(Recoverable(err)){ switchUntil=0; Log("Snapshot unavailable: "+err.Message); }
            CoopSave(null,null,value);
            if(enteringOlderJack&&WantedModel()==hash){
                savedJackPreset=ParseJackPreset(ReadIni("Jack","Preset",(MenuTabs.JackTeenPreset+1).ToString(CultureInfo.InvariantCulture)));
                jackPresetUntil=Environment.TickCount64+10000;
                string gameDir=Path.GetDirectoryName(Environment.ProcessPath??"");
                if(!HasJackVoice(gameDir))
                    Say("Jack voice files are missing. Jack (~14) uses the installed model; RDR1 speech needs JackVoice.");
                else Log("JackVoice files found; speech is handled by the external ASI");
            }
            Log($"Play as {model} (AppearAs={(value==""?"own":value)})");
        }catch(Exception ex) when(Recoverable(ex)){ Say("Appear as unavailable: "+ex.GetBaseException().Message); }
    }
    void RepairCharacter(uint hash){
        int ped=PLAYER.PLAYER_PED_ID();
        uint worn=ped!=0&&ENTITY.DOES_ENTITY_EXIST(ped)?ENTITY.GET_ENTITY_MODEL(ped):0;
        if(worn!=hash||!Status<bool>("SelfLook","Swapped")){
            var want=CoopMethod("SelfLook","Want");
            want.Invoke(null,new object[]{0u}); want.Invoke(null,new object[]{hash});
            resetOutfit=repairOutfit=true;
            Log($"Play as the chosen {hash:X8} again: we were {worn:X8}; Co-op asked to wear it");
            Say("Wearing the chosen character again");
            return;
        }
        int preset=CoopOutfit();
        DropForeignLastLook(hash,preset,"Play as chosen again");
        SelectLook(hash,preset); selectedLook=null;
        CoopMethod("SelfLook","Redress").Invoke(null,null);
        lastAction=Environment.TickCount64; foreignRedressAt=0; foreignRedresses=0;
        if(hash==Profile.OlderJack) jackYoungSig=0;
        Log($"Play as {hash:X8} (already worn): its own outfit {preset+1} put back");
        Say("Own outfit put back");
    }
    // A last outfit with Arthur's head is the saddlebag's, never a choice for anyone but Arthur: set aside as .bad.
    void DropForeignLastLook(uint model,int preset,string why){
        string path=LastLookPath(Root,model,preset);
        wornLooks.Remove((model,preset));
        try{
            if(!File.Exists(path)) return;
            var a=Profile.Read(path);
            if(!LastLookAllowed(model,a)){ File.Move(path,path+".bad",true); if(File.Exists(path+".cats"))File.Move(path+".cats",path+".cats.bad",true); Log($"Last outfit {Path.GetFileName(path)} set aside as .bad ({why}): it had Arthur's head"); }
        }catch(Exception ex) when(Recoverable(ex)){ Log("Last outfit check: "+ex.GetBaseException().Message); }
    }
    static bool HasArthurHead(Appearance a){ foreach(var t in a.Tags) if(ArthurHead(t.Drawable)) return true; return false; }
    static bool LastLookAllowed(uint model,Appearance a)=>model==Profile.Arthur||!HasArthurHead(a);
    // 1.6.5: only the story wardrobe models take clothes from the wardrobe, saddlebag and shops (Co-op's SelfLook.PlayerWardrobe:
    // Arthur, John, the Online bodies). For everyone else a native outfit change is the game putting Arthur's clothes on them.
    static bool TakesStoryClothes(uint model)=>model==Profile.John||model==Profile.Arthur||model==Profile.MpMale||model==Profile.MpFemale;
    static string CharacterName(uint model){ foreach(var c in MenuTabs.Characters) if(Profile.Joaat(c.model)==model) return c.label; return model.ToString("X8"); }
    // JohnLook (not Co-op) puts the own outfit back for Jack (~14): Co-op redresses on any look change of such a character, so
    // without this hand-over the moustache choice and Co-op would undo each other.
    static bool ForeignFlag()=>CoopContract.Current.Find<PropertyInfo>("SelfLook","ForeignTakenOver",false)!=null;
    static bool JohnLookTakesForeign(uint model)=>model==Profile.OlderJack&&ForeignFlag();

    // ---- 1.6.5 Arthur's saddlebag clothes on a character without a wardrobe (20 XII: Jack ~14 became "Arthur", the game said
    // the character can't change clothes, and Jack never came back). Never an outfit choice: no last outfit from it, the own
    // outfit goes back (Co-op's Redress; for Jack by JohnLook, else after Co-op's own try), at most 3 times per change.
    long foreignRedressAt, foreignSaidAt; int foreignRedresses;
    bool ForeignOnCharacter(long now,int ped,uint model,int preset){
        var key=(model,preset);
        if(selectedLook==key)selectedLook=null;
        nativeOutfitUntil=nativeHashSelectionUntil=0;
        string name=CharacterName(model);
        if(foreignRedressAt==0){
            DropForeignLastLook(model,preset,"saddlebag clothes");
            bool ours=JohnLookTakesForeign(model);
            foreignRedressAt=now+(ours?300:3000);
            Log($"Arthur's saddlebag clothes on {name} ({model:X8}, preset {preset+1}): {(ours?"its own outfit back":"Co-op puts its outfit back; JohnLook checks again in 3 s")}");
            if(foreignSaidAt==0||now-foreignSaidAt>60000){ foreignSaidAt=now; Say($"{name} can't wear the saddlebag clothes: own outfit back (JohnLook menu > Outfits)"); }
            return true;
        }
        if(now<foreignRedressAt)return true;
        if(foreignRedresses>=3){
            if(foreignRedresses==3){ foreignRedresses++; Log($"{name}: still Arthur's clothes after 3 tries; Character > Play as {name} (now) puts the character back"); }
            return true;
        }
        foreignRedresses++; foreignRedressAt=now+3000;
        SelectLook(model,preset); selectedLook=null;
        CoopMethod("SelfLook","Redress").Invoke(null,null);
        lastAction=now; jackYoungSig=0; jackBeardTries=0;
        Log($"{name}: own outfit {preset+1} put back over the saddlebag clothes (try {foreignRedresses})");
        return true;
    }

    // ---- 1.6.5 Jack (~14) moustache: off on every outfit by default (young), or one of player_jack's two (Hair tab).
    int jackBeard=MenuTabs.ParseBeard(ReadIni("Jack","Beard","0"));
    uint jackYoungSig; int jackBeardTries; bool jackBeardFlagSaid;
    internal static readonly uint JackStache=Profile.Joaat("mp_stache_mr1_lbt_009");
    internal static MetaTag JackStacheTag(int beard)=>new MetaTag{Drawable=JackStache,
        Albedo=Profile.Joaat(beard==2?"beard_mr1_000_c0_005_ab":"player_three_ms1_beard_000_c0_000_ab"),
        Normal=Profile.Joaat("beard_mr1_000_c0_000_nm"),Material=Profile.Joaat("beard_mr1_000_c0_000_m"),
        Palette=Profile.Joaat("metaped_tint_hair"),Tint0=11,Tint1=8,Tint2=15};
    internal static Appearance JackBeardLook(Appearance a,int beard){
        var b=new Appearance{Model=a.Model,Tags=new()};
        foreach(var t in a.Tags) if(t.Drawable!=JackStache) b.Tags.Add(t);
        if(beard>0&&b.Tags.Count<Appearance.MaxTags) b.Tags.Add(JackStacheTag(beard));
        return b;
    }
    bool JackBeardStep(long now,int ped,Appearance current,uint sig){
        var want=JackHeadLook(current,jackHair,jackBeard);   // 1.6.9: the whole young head, not only the moustache
        if(SameAppearance(want,current)){ jackBeardTries=0; return false; }
        if(!JohnLookTakesForeign(Profile.OlderJack)){
            if(!jackBeardFlagSaid){ jackBeardFlagSaid=true; Log("Jack (~14) moustache: this Co-op build can't hand its outfit fix to JohnLook (SelfLook.ForeignTakenOver): left as the outfit has it"); }
            return false;
        }
        if(sig==jackYoungSig||jackBeardTries>=3)return false;
        jackYoungSig=sig; jackBeardTries++;
        Apply(ped,want); JackExpressions(ped);
        if(appliedLooks.Count>64)appliedLooks.Clear();
        appliedLooks.Add(Fingerprint(want));
        lastAction=now; sampleLook=null; scanAfter=now+600;
        Log($"Jack (~14): young head, {MenuTabs.JackHairs[jackHair]} hair, {MenuTabs.JackBeards[jackBeard]}, pieces {current.Tags.Count} -> {want.Tags.Count}");
        return true;
    }
    void SetJackHair(int n){
        jackHair=MenuTabs.ParseHair(n.ToString(CultureInfo.InvariantCulture));
        SaveIni("Jack","Hair",jackHair.ToString(CultureInfo.InvariantCulture));
        Log("Jack (~14) hair: "+MenuTabs.JackHairs[jackHair]);
        PutJackHead();
    }
    void SetJackBeard(int n){
        jackBeard=MenuTabs.ParseBeard(n.ToString(CultureInfo.InvariantCulture));
        SaveIni("Jack","Beard",jackBeard.ToString(CultureInfo.InvariantCulture));
        Log("Jack (~14) beard: "+MenuTabs.JackBeards[jackBeard]);
        PutJackHead();
    }
    void PutJackHead(){
        jackYoungSig=0; jackBeardTries=0;
        try{
            int ped=PLAYER.PLAYER_PED_ID();
            if(ped==0||!ENTITY.DOES_ENTITY_EXIST(ped)||ENTITY.GET_ENTITY_MODEL(ped)!=Profile.OlderJack){ Say("Saved: Jack (~14) wears it next time"); return; }
            var (a,cats)=CaptureCats(ped);
            var want=JackHeadLook(a,jackHair,jackBeard);
            if(!SameAppearance(want,a)){
                Apply(ped,want); JackExpressions(ped); appliedLooks.Add(Fingerprint(want)); lastAction=Environment.TickCount64;
                wornLooks.Remove((Profile.OlderJack,CoopOutfit()));
            }
            Say($"Jack: {MenuTabs.JackHairs[jackHair]} hair, {MenuTabs.JackBeards[jackBeard]}");
        }catch(Exception ex) when(Recoverable(ex)){ Say("Jack head: "+ex.GetBaseException().Message); }
    }

    // ---- 1.6.5 weapons after a model change (20 XII: the epilogue boy Jack got 8 dynamite). A new player ped can come with
    // its model's own loadout; for 6 s after the change no thrown weapon may go above what the player had before it.
    static readonly string[] ThrownWeapons={"WEAPON_THROWN_DYNAMITE","WEAPON_THROWN_MOLOTOV","WEAPON_THROWN_THROWING_KNIVES",
        "WEAPON_THROWN_TOMAHAWK","WEAPON_THROWN_TOMAHAWK_ANCIENT","WEAPON_THROWN_BOLAS","WEAPON_THROWN_POISONBOTTLE"};
    static readonly uint RemoveReasonDefault=Profile.Joaat("REMOVE_REASON_DEFAULT");
    readonly Dictionary<uint,int> thrownAmmo=new();
    int thrownPed; long thrownWindowUntil, thrownAt;
    internal static int ClampThrown(int before,int have)=>have>before?Math.Max(0,before):have;
    void WeaponsAfterSwap(int oldPed,int newPed,uint model){
        thrownWindowUntil=Environment.TickCount64+6000;
        Log($"Weapons: new player ped {newPed} ({model:X8}, was {oldPed}): thrown weapons kept at their count from before ({string.Join(", ",thrownAmmo.Where(p=>p.Value>0).Select(p=>$"{p.Key:X8}x{p.Value}"))})");
    }
    void WeaponTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(now<thrownAt)return;
        thrownAt=now+500;
        try{
            int ped=PLAYER.PLAYER_PED_ID();
            if(ped==0||!ENTITY.DOES_ENTITY_EXIST(ped)||ENTITY.IS_ENTITY_DEAD(ped))return;
            if(thrownPed!=0&&ped!=thrownPed&&now>=thrownWindowUntil){ thrownWindowUntil=now+6000; thrownPed=ped; }
            bool window=now<thrownWindowUntil&&!Status<bool>("MissionProbe","InMissionScene");
            foreach(string name in ThrownWeapons){
                uint hash=Profile.Joaat(name);
                int have=WEAPON.HAS_PED_GOT_WEAPON(ped,hash,0,false)?WEAPON.GET_AMMO_IN_PED_WEAPON(ped,hash):0;
                if(!window){ thrownAmmo[hash]=have; continue; }
                thrownAmmo.TryGetValue(hash,out int before);
                int keep=ClampThrown(before,have);
                if(keep==have)continue;
                if(keep<=0)WEAPON.REMOVE_WEAPON_FROM_PED(ped,hash,true,RemoveReasonDefault);
                else WEAPON.SET_PED_AMMO(ped,hash,keep);
                Log($"Weapons: {name} {have} -> {keep} after the model change (the new model's own loadout)");
            }
            thrownPed=ped;
        }catch(Exception ex) when(Recoverable(ex)){ thrownAt=now+5000; Log("Weapons check: "+ex.GetBaseException().Message); }
    }

    // ---- 1.6.6 Dead Eye, Eagle Eye, health and cores after a model change (20 XII 02:10: neither ability worked after the
    // changes to Jack, Charles and Arthur, and a change took health and cores; Co-op had switched nothing off). Co-op swaps
    // with SET_PLAYER_MODEL, a new player ped. JohnLook keeps the last values of the old ped and, 1 s after the change, puts
    // them back on the new one, switches Dead Eye (unless Co-op's slow-motion rule has it off) and Eagle Eye on, and checks
    // twice more (+2.5 s, +4 s: game scripts can switch them off after the swap). Logged each time.
    // Full bars and fortification belong to the same inventory across explicit Play As requests.
    // Never use a previous life or an unrelated story transition as a source of bonuses.
    // Optional locomotion override for testing JMAO with John and Arthur in the same game.
    // The local animation assets still determine what each archetype actually looks like.
    static readonly bool PerCharacterWalkEnabled=ReadIni("Walk","Enabled","No").Equals("Yes",StringComparison.OrdinalIgnoreCase);
    static readonly string JohnArchetype=ReadIni("Walk","John","cowboy_e");
    internal static bool UsesJohnWalk(uint model)=>model==Profile.John||model==Profile.OlderJack;
    int walkPed;
    string walkWanted;
    long walkCheckAt, walkDeadline;
    bool walkApplied;

    void CharacterWalkTick(object sender,EventArgs e)
    {
        long now=Environment.TickCount64;
        if(now<walkCheckAt) return;
        walkCheckAt=now+250;
        try
        {
            int ped=PLAYER.PLAYER_PED_ID();
            if(ped==0||!CanRepair(ped)||!PED.IS_PED_ON_FOOT(ped)) return;
            uint model=ENTITY.GET_ENTITY_MODEL(ped);
            string wanted=UsesJohnWalk(model)&&!string.IsNullOrWhiteSpace(JohnArchetype)?JohnArchetype.Trim():null;
            if(ped!=walkPed||wanted!=walkWanted)
            {
                if(walkApplied&&ped==walkPed)
                    PED._CLEAR_PED_DESIRED_LOCO_FOR_MODEL(ped);
                walkPed=ped;
                walkWanted=wanted;
                walkApplied=false;
                walkDeadline=now+6000;
                if(wanted==null) return;
                PED._REQUEST_MOTION_TYPE_ASSET(Profile.Joaat(wanted),ped);
                Log($"Walk: requested {wanted} for model {model:X8}");
                return;
            }
            if(walkApplied||wanted==null||walkDeadline==0) return;
            if(PED.HAS_MOTION_TYPE_ASSET_LOADED(Profile.Joaat(wanted),ped))
            {
                PED._SET_PED_DESIRED_LOCO_FOR_MODEL(ped,wanted);
                walkApplied=true;
                Log($"Walk: applied {wanted} to model {model:X8}");
            }
            else if(now>=walkDeadline)
            {
                walkDeadline=0;
                Log($"Walk: {wanted} did not load for model {model:X8}; kept the existing walk");
            }
        }
        catch(Exception ex) when(Recoverable(ex))
        {
            walkDeadline=0;
            walkCheckAt=now+5000;
            Log("Walk: "+ex.GetBaseException().Message);
        }
    }

    int previousMax;
    int storyDeadEyeLevel=-1;
    bool storyDeadEyeTagging;
    float previousStamina;
    readonly float[] goldCore=new float[3], goldBar=new float[3];
    readonly int[] baseRank=new int[3], bonusRank=new int[3];
    long capturedAt, switchUntil;
    uint switchTo;
    bool carryStats;
    internal static float RemainingGold(float seconds,long elapsedMs)=>
        float.IsFinite(seconds)&&seconds>0&&elapsedMs>=0?Math.Max(0f,seconds-elapsedMs/1000f):0f;
    internal static float BarDelta(float saved,float current,float maximum)=>
        float.IsFinite(saved)&&float.IsFinite(current)&&float.IsFinite(maximum)&&saved>=0&&current>=0&&maximum>0
        ?Math.Clamp(Math.Min(saved,maximum)-current,-1000f,1000f):0;
    // 1.6.10 (test run 2, 14:52:06): Sadie and Charles have no player attributes: cores read -2147483648, Dead Eye 0, stamina
    // of another scale. Such a reading never replaces the last good snapshot (else the way back to John restores those).
    internal static bool ValidStats(int health,int max,int[] cores,float deadEye){
        if(health<=0||max<=0||health>max||!float.IsFinite(deadEye)||deadEye<0) return false;
        foreach(int c in cores) if(c<0||c>100) return false;
        return true;
    }
    bool StatsReadable(int ped,string why){
        var c=new int[3]; for(int i=0;i<3;i++) c[i]=ATTRIBUTE._GET_ATTRIBUTE_CORE_VALUE(ped,i);
        bool ok=ValidStats(ENTITY.GET_ENTITY_HEALTH(ped),ENTITY.GET_ENTITY_MAX_HEALTH(ped,false),c,PLAYER._SPECIAL_ABILITY_GET_AMOUNT_CACHED(PLAYER.PLAYER_ID()));
        if(!ok&&ped!=statsRejectedPed){ statsRejectedPed=ped; Log($"Stats of ped {ped} ({ENTITY.GET_ENTITY_MODEL(ped):X8}) not taken ({why}): cores {c[0]}/{c[1]}/{c[2]}; the last good snapshot is kept"); }
        return ok;
    }
    int statsRejectedPed;
    void CaptureSwitch(uint target){
        int ped=PLAYER.PLAYER_PED_ID();
        switchUntil=0;
        if(ped==0||!ENTITY.DOES_ENTITY_EXIST(ped)||ENTITY.IS_ENTITY_DEAD(ped)||!PED.IS_PED_HUMAN(ped)) return;
        // A second selection while a swap is settling retains the original snapshot.
        long now=Environment.TickCount64;
        if((abilityRestoreAt==0||abilityRestores>0||!carryStats||now-capturedAt>5000)&&StatsReadable(ped,"Play as")){
            savedHealth=ENTITY.GET_ENTITY_HEALTH(ped);
            previousMax=ENTITY.GET_ENTITY_MAX_HEALTH(ped,false);
            previousStamina=PED._GET_PED_STAMINA(ped);
            savedDeadEye=PLAYER._SPECIAL_ABILITY_GET_AMOUNT_CACHED(PLAYER.PLAYER_ID());
            for(int i=0;i<3;i++){
                savedCores[i]=ATTRIBUTE._GET_ATTRIBUTE_CORE_VALUE(ped,i);
                baseRank[i]=ATTRIBUTE.GET_ATTRIBUTE_BASE_RANK(ped,i);
                bonusRank[i]=ATTRIBUTE.GET_ATTRIBUTE_BONUS_RANK(ped,i);
                goldCore[i]=ATTRIBUTE._IS_ATTRIBUTE_CORE_OVERPOWERED(ped,i)?ATTRIBUTE._GET_ATTRIBUTE_CORE_OVERPOWER_SECONDS_LEFT(ped,i):0;
                goldBar[i]=ATTRIBUTE._IS_ATTRIBUTE_OVERPOWERED(ped,i)?ATTRIBUTE._GET_ATTRIBUTE_OVERPOWER_SECONDS_LEFT(ped,i):0;
            }
            capturedAt=now;
        }
        abilityPed=ped; switchTo=target; switchUntil=now+8000;
        Log($"Play as snapshot {target:X8}: {AbilityLine(PLAYER.PLAYER_ID(),ped)}");
    }
    void RestoreCapacity(int ped){
        for(int i=0;i<3;i++){
            // Copy only an earned rank lost in the model reset. Never grant XP or drop a higher rank.
            if(baseRank[i]>0&&baseRank[i]<=10&&baseRank[i]>ATTRIBUTE.GET_ATTRIBUTE_BASE_RANK(ped,i))
                ATTRIBUTE.SET_ATTRIBUTE_BASE_RANK(ped,i,baseRank[i]);
            if(bonusRank[i]>0&&bonusRank[i]<=2&&bonusRank[i]>ATTRIBUTE.GET_ATTRIBUTE_BONUS_RANK(ped,i))
                ATTRIBUTE.SET_ATTRIBUTE_BONUS_RANK(ped,i,bonusRank[i]);
        }
        if(previousMax>=savedHealth&&previousMax>ENTITY.GET_ENTITY_MAX_HEALTH(ped,false)&&previousMax<=1000)
            ENTITY.SET_ENTITY_MAX_HEALTH(ped,previousMax);
    }
    void RestoreExtras(int ped,long now){
        float delta=BarDelta(previousStamina,PED._GET_PED_STAMINA(ped),PED._GET_PED_MAX_STAMINA(ped));
        if(Math.Abs(delta)>0.1f) PED._CHANGE_PED_STAMINA(ped,delta);
        for(int i=0;i<3;i++){
            float core=RemainingGold(goldCore[i],now-capturedAt),bar=RemainingGold(goldBar[i],now-capturedAt);
            if(core>0&&!ATTRIBUTE._IS_ATTRIBUTE_CORE_OVERPOWERED(ped,i)) ATTRIBUTE._ENABLE_ATTRIBUTE_CORE_OVERPOWER(ped,i,core,false);
            if(bar>0&&!ATTRIBUTE._IS_ATTRIBUTE_OVERPOWERED(ped,i)) ATTRIBUTE.ENABLE_ATTRIBUTE_OVERPOWER(ped,i,bar,false);
        }
    }
    static string BonusLine(int ped)=>string.Join(", ",Enumerable.Range(0,3).Select(i=>
        $"{i}:rank {ATTRIBUTE.GET_ATTRIBUTE_BASE_RANK(ped,i)}+{ATTRIBUTE.GET_ATTRIBUTE_BONUS_RANK(ped,i)} gold core/ring {ATTRIBUTE._GET_ATTRIBUTE_CORE_OVERPOWER_SECONDS_LEFT(ped,i):0.0}/{ATTRIBUTE._GET_ATTRIBUTE_OVERPOWER_SECONDS_LEFT(ped,i):0.0}"));

    int abilityPed, abilityRestores, savedHealth=-1;
    long abilityAt, abilityRestoreAt;
    readonly int[] savedCores={-1,-1,-1};   // 0 health, 1 stamina, 2 Dead Eye
    float savedDeadEye=-1;
    static bool CoopDeadEyeOff()=>CoopContract.Current.Find<FieldInfo>("SlowMo","_deadEyeOff",false)?.GetValue(null) is true;
    internal static int RestoredHealth(int saved,int max,int now)=>saved<=0?now:max>0?Math.Min(saved,max):saved;
    static string AbilityLine(int player,int ped)=>
        $"health {ENTITY.GET_ENTITY_HEALTH(ped)}/{ENTITY.GET_ENTITY_MAX_HEALTH(ped,false)}, cores {ATTRIBUTE._GET_ATTRIBUTE_CORE_VALUE(ped,0)}/{ATTRIBUTE._GET_ATTRIBUTE_CORE_VALUE(ped,1)}/{ATTRIBUTE._GET_ATTRIBUTE_CORE_VALUE(ped,2)}, "+
        $"Dead Eye {PLAYER._SPECIAL_ABILITY_GET_AMOUNT_CACHED(player).ToString("0.#",CultureInfo.InvariantCulture)} (active {PLAYER._IS_SPECIAL_ABILITY_ACTIVE(player)}), Eagle Eye enabled {PLAYER._IS_SECONDARY_SPECIAL_ABILITY_ENABLED(player)}, stamina {PED._GET_PED_STAMINA(ped):0.#}/{PED._GET_PED_MAX_STAMINA(ped):0.#}, {BonusLine(ped)}";
    void AbilityTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(now<abilityAt)return;
        abilityAt=now+250;
        try{
            int player=PLAYER.PLAYER_ID(), ped=PLAYER.PLAYER_PED_ID();
            if(ped==0||!ENTITY.DOES_ENTITY_EXIST(ped)||ENTITY.IS_ENTITY_DEAD(ped)){ abilityPed=0; abilityRestoreAt=0; switchUntil=0; capturedAt=0; carryStats=false; savedHealth=-1; savedDeadEye=-1; Array.Fill(savedCores,-1); return; }   // death: the game's own respawn
            uint abilityModel=ENTITY.GET_ENTITY_MODEL(ped);
            if(abilityRestoreAt==0&&(abilityPed==0||abilityPed==ped)&&(abilityModel==Profile.Arthur||abilityModel==Profile.John))
            {
                int level=PLAYER._GET_DEADEYE_ABILITY_LEVEL(player);
                if(level>=0&&level<=5)
                {
                    storyDeadEyeLevel=level;
                    storyDeadEyeTagging=PLAYER._GET_IS_DEADEYE_TAGGING_ENABLED(player);
                }
            }
            if(abilityPed!=0&&ped!=abilityPed){
                carryStats=now<=switchUntil&&switchUntil!=0;
                abilityRestoreAt=now+1000; abilityRestores=0;
                Log($"Abilities before the model change (ped {abilityPed} -> {ped}): health {savedHealth}, cores {savedCores[0]}/{savedCores[1]}/{savedCores[2]}, Dead Eye {savedDeadEye.ToString("0.#",CultureInfo.InvariantCulture)}");
            }
            abilityPed=ped;
            if(abilityRestoreAt!=0){
                if(now<abilityRestoreAt||!PED.IS_PED_READY_TO_RENDER(ped))return;
                bool first=abilityRestores==0, coopOff=CoopDeadEyeOff();
                if(first){
                    // The switch deadline bounds the operation. Gold still expires from the original capture time.
                    carryStats=carryStats&&capturedAt!=0&&ENTITY.GET_ENTITY_MODEL(ped)==switchTo;
                    if(carryStats){ switchUntil=0; RestoreCapacity(ped); }
                    int h=RestoredHealth(savedHealth,ENTITY.GET_ENTITY_MAX_HEALTH(ped,false),ENTITY.GET_ENTITY_HEALTH(ped));
                    if(h!=ENTITY.GET_ENTITY_HEALTH(ped))ENTITY.SET_ENTITY_HEALTH(ped,h,0);
                    for(int i=0;i<3;i++) if(savedCores[i]>=0) ATTRIBUTE._SET_ATTRIBUTE_CORE_VALUE(ped,i,savedCores[i]);
                    if(carryStats) RestoreExtras(ped,now);
                    float have=PLAYER._SPECIAL_ABILITY_GET_AMOUNT_CACHED(player);
                    if(savedDeadEye>have+0.5f) PLAYER._SPECIAL_ABILITY_RESTORE_BY_AMOUNT(player,savedDeadEye-have,0,0,1);
                    else if(carryStats&&savedDeadEye>=0&&have>savedDeadEye+0.5f) PLAYER._SPECIAL_ABILITY_DRAIN_BY_AMOUNT(player,have-savedDeadEye,0);
                }
                if(!coopOff)
                {
                    PLAYER._SPECIAL_ABILITY_SET_DISABLED(player,false);
                    if(abilityModel==Profile.OlderJack&&storyDeadEyeLevel>0)
                    {
                        if(PLAYER._GET_DEADEYE_ABILITY_LEVEL(player)!=storyDeadEyeLevel)
                            PLAYER._SET_DEADEYE_ABILITY_LEVEL(player,storyDeadEyeLevel);
                        if(PLAYER._GET_IS_DEADEYE_TAGGING_ENABLED(player)!=storyDeadEyeTagging)
                            PLAYER._SET_DEADEYE_TAGGING_ENABLED(player,storyDeadEyeTagging);
                        if(first) Log($"Jack Dead Eye: applied story level {storyDeadEyeLevel}, marking {storyDeadEyeTagging}");
                    }
                }
                PLAYER._ENABLE_EAGLEEYE(player,true);
                PLAYER._SECONDARY_SPECIAL_ABILITY_SET_DISABLED(player,false);
                Log($"Abilities after the model change ({(first?"put back":"checked again")}): {AbilityLine(player,ped)}{(coopOff?"; Dead Eye left off: Co-op's slow-motion rule":"; Dead Eye and Eagle Eye switched on")}");
                abilityRestores++;
                abilityRestoreAt=abilityRestores<3?now+1500:0;
                return;
            }
            if(now<=switchUntil||!StatsReadable(ped,"periodic"))return;
            savedHealth=ENTITY.GET_ENTITY_HEALTH(ped);
            for(int i=0;i<3;i++) savedCores[i]=ATTRIBUTE._GET_ATTRIBUTE_CORE_VALUE(ped,i);
            savedDeadEye=PLAYER._SPECIAL_ABILITY_GET_AMOUNT_CACHED(player);
        }catch(Exception ex) when(Recoverable(ex)){ abilityAt=now+5000; Log("Abilities: "+ex.GetBaseException().Message); }
    }

    // ---- 1.6.5 Charles in Arthur's clothes: the Online male body with Charles's head, hair and skin (his own body pieces, so
    // the colour matches his face), at Charles's height. The face and skin are learned from any stable look of Charles with
    // his own head (20 XII: none was captured, so the Online mode never started and Co-op's fix left "Arthur" behind).
    float charlesHeight=ParseHeight(ReadIni("Charles","Height","0"));
    readonly List<float> charlesHeights=new();
    int onlineScalePed; float onlineScale=1f; long onlineScaleAt; bool charlesHeightMissingSaid;
    static float ParseHeight(string v)=>float.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out float h)&&h>1f&&h<2.5f?h:0f;
    internal static float CompanionScale(float companion,float online)=>companion<=0||online<=0?1f:Math.Clamp(companion/online,0.9f,1.15f);
    static float PedHeight(int ped){
        if(PED.IS_PED_ON_MOUNT(ped)||PED.IS_PED_RAGDOLL(ped)||ENTITY.GET_ENTITY_SPEED(ped)>0.15f||!PED.IS_PED_READY_TO_RENDER(ped))return 0;
        int h=ENTITY.GET_ENTITY_BONE_INDEX_BY_NAME(ped,"SKEL_Head"), l=ENTITY.GET_ENTITY_BONE_INDEX_BY_NAME(ped,"SKEL_L_Foot"), r=ENTITY.GET_ENTITY_BONE_INDEX_BY_NAME(ped,"SKEL_R_Foot");
        if(h<0||l<0||r<0)return 0;
        float d=ENTITY.GET_WORLD_POSITION_OF_ENTITY_BONE(ped,h).Z-Math.Min(ENTITY.GET_WORLD_POSITION_OF_ENTITY_BONE(ped,l).Z,ENTITY.GET_WORLD_POSITION_OF_ENTITY_BONE(ped,r).Z);
        return d>1f&&d<2.5f?d:0;
    }
    void LearnCompanionFace(uint model,int ped,Appearance current,uint[] cats){
        uint head=HeadOf(current,cats);
        if(head==0||ArthurHead(head)||AnyJohn(head))return;
        string name=Profile.CompanionName(model), path=CompanionFacePath(model);
        try{
            var (face,fc)=CompanionFace(current,cats,true);
            int skin=0; foreach(uint c in fc) if(IsBody(c)) skin++;
            if(skin==0)return;
            if(!File.Exists(path)||!SameAppearance(Profile.Read(path),face)){
                Directory.CreateDirectory(Root);
                Profile.Save(path,face); SaveCats(path,fc);
                Log($"{name}: face and skin learned from the worn look ({face.Tags.Count} pieces, {skin} skin): used when the saddlebag puts Arthur's clothes on");
            }
        }catch(InvalidDataException ex){ Log($"{name} face not learned: {ex.Message}"); }
        if(model==Profile.Charles&&charlesHeights.Count<7){
            float h=PedHeight(ped);
            if(h>0){
                charlesHeights.Add(h);
                if(charlesHeights.Count==5){
                    var sorted=charlesHeights.OrderBy(x=>x).ToList();
                    charlesHeight=sorted[2];
                    SaveIni("Charles","Height",charlesHeight.ToString("0.000",CultureInfo.InvariantCulture));
                    Log($"Charles: height {charlesHeight:0.000} m (head to feet, median of 5) for the Online body's scale");
                }
            }
        }
    }
    static bool CompanionSkin(uint online,bool option)=>option||online==Profile.MpMale;   // Charles always brings his skin
    void CompanionScaleTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(now<onlineScaleAt)return;
        onlineScaleAt=now+1000;
        try{
            int ped=OnlinePed(out uint online);
            bool charles=ped!=0&&online==Profile.MpMale&&File.Exists(ActivePath(online));
            if(!charles){
                if(onlineScalePed!=0&&onlineScalePed==PLAYER.PLAYER_PED_ID()&&ENTITY.DOES_ENTITY_EXIST(onlineScalePed)){ PED._SET_PED_SCALE(onlineScalePed,1f); Log("Online body: scale 1 again (Charles off)"); }
                onlineScalePed=0; return;
            }
            if(onlineScalePed!=ped){
                if(charlesHeight<=0){
                    if(!charlesHeightMissingSaid){ charlesHeightMissingSaid=true; Log("Charles on the Online body: his height is not known yet (play as Charles once, standing): scale 1"); }
                    return;
                }
                float h=PedHeight(ped);
                if(h<=0)return;
                onlineScale=CompanionScale(charlesHeight,h); onlineScalePed=ped;
                Log($"Charles on the Online body: scale {onlineScale:0.000} (Charles {charlesHeight:0.000} m, Online body {h:0.000} m)");
            }
            PED._SET_PED_SCALE(ped,onlineScale);
        }catch(Exception ex) when(Recoverable(ex)){ onlineScaleAt=now+5000; Log("Charles scale: "+ex.GetBaseException().Message); }
    }
    static int ParseJackPreset(string value)=>int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int preset)&&
        preset>=1&&preset<=200?preset-1:MenuTabs.JackTeenPreset;
    static bool HasJackVoice(string gameDir)=>!string.IsNullOrEmpty(gameDir)&&File.Exists(Path.Combine(gameDir,"JackVoice.asi"))&&
        Directory.Exists(Path.Combine(gameDir,"JackVoice"));
    static void CoopSave(string section,string key,string value){
        if(section==null) CoopMethod("SettingsTab","SaveAppear").Invoke(null,new object[]{value,false});
        else if(!(bool)CoopMethod("SettingsTab","Save").Invoke(null,new object[]{section,key,value}))
            throw new InvalidOperationException("Co-op did not save "+key);
    }
    void NextPadMenu(){
        string next=MenuTabs.NextPad(padMenu?padSetting:"No");
        WriteControl("PadMenu",next+"   ; controller, hold ~1 s: RBDown, DpadDown (also the game's radar menu), Select, L3R3, No");
        padMenu=SetPadCombo(next); padSetting=padMenu?next:padSetting;
        Log($"Controller shortcut: {MenuTabs.PadLabel(next)}");
    }
    // One [Controls] value written in place (the old file kept as JohnLook.ini.bak); other lines untouched.
    static void WriteControl(string key,string valueAndNote)=>SaveIni("Controls",key,valueAndNote);
    bool OurListOpen(){ try{ return ourList!=null&&ReferenceEquals(CurrentList(),ourList); }catch(Exception ex) when(Recoverable(ex)){ return false; } }
    void SwitchTab(int by){
        tab=MenuTabs.Step(tab,by);
        OpenMenu(0,true);
    }
    static readonly uint FrontendLB=Profile.Joaat("INPUT_FRONTEND_LB"), FrontendRBTab=Profile.Joaat("INPUT_FRONTEND_RB");
    void TabTick(object sender,EventArgs e){
        if(ourList==null)return;
        if(!OurListOpen()){   // closed (B/Esc, a row, another list): forget it so no later check takes it for open
            if(reopenRow<0&&pendingMenuAction==null){ ourList=null; Log("Menu closed"); }
            return;
        }
        if(PAD.IS_USING_KEYBOARD_AND_MOUSE(0))return;
        // Co-op's list turns LB/RB into Q/E and ignores them; JohnLook reads the same frame's buttons.
        if(PAD.IS_DISABLED_CONTROL_JUST_PRESSED(0,FrontendLB))SwitchTab(-1);
        else if(PAD.IS_DISABLED_CONTROL_JUST_PRESSED(0,FrontendRBTab))SwitchTab(1);
    }

    // 1.5.15: the saddlebag wardrobe changes clothes on horseback (1812): John's face comes back without getting off.
    // [Repair] OnHorse=No waits for the ground as before.
    static bool repairOnHorse=true;
    static bool RepairState(bool mounted,bool vehicle,bool swimming,bool ragdoll,bool onHorse)=>!vehicle&&!swimming&&!ragdoll&&(!mounted||onHorse);

    // 1.5.15: Co-op preset outfits with no clothes are left out of the list (John: 25-32 found empty in 1812). One worn
    // from the list and found empty (only face and body pieces) is added to [Presets] in JohnLook.ini for that model.
    (uint model,int preset,long at) presetCheck;
    static HashSet<int> EmptyPresetsFor(uint model){
        if(model==0) return new HashSet<int>();
        // 1.6.10: all 14 outfits of player_jack.ymt have clothes; 1.6.9b marked every one empty (test run 2): never skip one
        if(model==Profile.OlderJack) return new HashSet<int>();
        string v=ReadIni("Presets",model==Profile.John?"John":model.ToString("X8"),null);
        return v!=null?MenuTabs.ParseList(v):model==Profile.John?new HashSet<int>(MenuTabs.JohnEmptyDefault):new HashSet<int>();
    }
    // Clothes = pieces that are neither face (Face(): head, hair, beard, eyes, teeth...) nor body skin.
    // 1.6.10: since 1.6.9 a piece JohnLook does not know has category 0, and that is a garment (test run 2: Jack's presets
    // 11 and 14 read "0 clothing" with 18 and 23 pieces and were put on the empty list, until only the fallback was left).
    internal static int ClothingPieces(uint[] cats)=>cats.Count(c=>!CompanionPart(c,true));
    // John's unknown drawables deliberately have no category. After a validated
    // capture they still count as outfit pieces for native wardrobe detection.
    static int NativeClothingPieces(uint model,uint[] cats)=>model==Profile.John
        ?cats.Count(c=>!CompanionPart(c,true)):ClothingPieces(cats);
    void ChoosePreset(uint model,int preset){
        try {
            int ped=PLAYER.PLAYER_PED_ID();
            if(ped==0||!ENTITY.DOES_ENTITY_EXIST(ped)||ENTITY.GET_ENTITY_MODEL(ped)!=model||
               !Status<bool>("SelfLook","Swapped")||preset<0||preset>=Status<int>("SelfLook","OutfitCount"))
                throw new InvalidOperationException("The selected character or outfit is no longer available");
            if(model==Profile.OlderJack)jackPresetUntil=0;
            CoopSave("Coop","AppearOutfit",preset.ToString());
            presetCheck=(model,preset,Environment.TickCount64+2000);
        }catch(Exception ex) when(Recoverable(ex)){ Say("Outfit unavailable: "+ex.GetBaseException().Message); }
    }
    void PresetCheckTick(object sender,EventArgs e){
        var pc=presetCheck;
        if(pc.at==0||Environment.TickCount64<pc.at) return;
        presetCheck=default;
        try{
            int ped=PLAYER.PLAYER_PED_ID();
            if(!CanRepair(ped)||ENTITY.GET_ENTITY_MODEL(ped)!=pc.model||CoopOutfit()!=pc.preset)return;
            var (a,cats)=CaptureCats(ped);
            int clothes=ClothingPieces(cats);
            Log($"Preset {pc.preset+1} on {pc.model:X8}: {a.Tags.Count} pieces, {clothes} clothing");
            if(clothes>0){
                if(pc.model==Profile.OlderJack&&HeadOf(a,cats)!=0&&a.Tags.Count==PED._GET_NUM_COMPONENTS_IN_PED(ped))
                    SaveIni("Jack","Preset",(pc.preset+1).ToString(CultureInfo.InvariantCulture));
                return;
            }
            var empty=EmptyPresetsFor(pc.model); empty.Add(pc.preset);
            SaveIni("Presets",pc.model==Profile.John?"John":pc.model.ToString("X8"),MenuTabs.FormatList(empty));
            Say($"Stroj {pc.preset+1} nie ma ubran: pomijam go na liscie");
        }catch(Exception ex) when(Recoverable(ex)){ Log("Preset check: "+ex.GetBaseException().Message); }
    }

    // ---- 1.5.14 graphic panel ([Controls] Gui=Graphic) ----
    // Drawn every frame with Co-op's Ui while open; the same MenuTabs rows and RowAction as the list. Actions run in
    // place and the panel refreshes (no close/reopen, so nothing can flicker). The game's controls are off only while it
    // is open and for 250 ms after B/Esc (so that press doesn't also reach the game).
    static bool gui;
    static string GuiNote(bool g)=>(g?"Graphic":"List")+"       ; menu: List (Co-op's list) or Graphic (drawn panel: tabs, characters, slot preview)";
    bool guiOpen, guiDirty;
    int guiSel, guiHeldDir, guiPreviewFor=-1;
    long guiRefreshAt, guiSuppressUntil, guiRepeatAt, guiHiddenSince, guiReadyAt, guiListAt;
    int guiListRow=-1;
    List<(string label,string id)> guiRows=new();
    List<Action> guiActs=new();
    MenuState guiState=new();
    string guiPreview="";
    static readonly uint FeUp=Profile.Joaat("INPUT_FRONTEND_UP"), FeDown=Profile.Joaat("INPUT_FRONTEND_DOWN"), FeLeft=Profile.Joaat("INPUT_FRONTEND_LEFT"),
        FeRight=Profile.Joaat("INPUT_FRONTEND_RIGHT"), FeAccept=Profile.Joaat("INPUT_FRONTEND_ACCEPT"), FeCancel=Profile.Joaat("INPUT_FRONTEND_CANCEL");

    void SetGui(bool on){
        WriteControl("Gui",GuiNote(on));
        gui=on;
        Log("Menu style: "+(on?"Graphic":"List"));
        // From the list, its Keep() reopens through OpenMenu, which now opens the panel; from the panel, open the list here.
        // The list opens 150 ms later: Co-op reads the Enter or A that chose this row in its own tick, and must find no list.
        if(!on&&guiOpen){ int row=guiSel; CloseGui("menu style List",false); guiListRow=row; guiListAt=Environment.TickCount64+150; }
    }
    void OpenGui(int start){
        bool was=guiOpen;
        guiOpen=true; guiSel=start; guiHeldDir=0; guiHiddenSince=0;
        if(!was) guiReadyAt=Environment.TickCount64+200;   // the press that opened it (the list's Enter or A) is not a choice here
        RefreshGui(Environment.TickCount64);
        if(!was) Log($"Menu opened (graphic, {MenuTabs.Names[tab]}, {guiState.Who})");
    }
    void CloseGui(string why,bool suppress=true){
        if(!guiOpen) return;
        guiOpen=false; guiHeldDir=0;
        if(suppress) guiSuppressUntil=Environment.TickCount64+250;
        Log("Menu closed (graphic: "+why+")");
    }
    void RefreshGui(long now){
        guiState=ReadState();
        guiRows=MenuTabs.Rows(tab,guiState);
        guiActs=guiRows.Select(r=>RowAction(r.id,guiState)).ToList();
        guiSel=Math.Max(0,Math.Min(guiSel,guiRows.Count-1));
        guiDirty=false; guiRefreshAt=now+750; guiPreviewFor=-1;   // Play as takes a moment: the panel follows it
    }
    void GuiStep(GuiCmd c){
        var (t,s)=GuiModel.Step(tab,guiSel,guiRows.Count,c);
        bool newTab=t!=tab;
        tab=t; guiSel=s; guiPreviewFor=-1;
        if(newTab) RefreshGui(Environment.TickCount64);
    }
    void GuiAccept(){
        if(guiSel<0||guiSel>=guiActs.Count||guiActs[guiSel]==null) return;   // a note: its full text is in the preview
        guiActs[guiSel]();
        guiDirty=true;
    }
    bool GuiKey(KeyEventArgs e){
        if(e.Control||e.Alt) return false;
        if(Environment.TickCount64<guiReadyAt) return e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space;
        switch(e.KeyCode){
            case Keys.Up: GuiStep(GuiCmd.Up); return true;
            case Keys.Down: GuiStep(GuiCmd.Down); return true;
            case Keys.Q: case Keys.Left: GuiStep(GuiCmd.TabLeft); return true;
            case Keys.E: case Keys.Right: GuiStep(GuiCmd.TabRight); return true;
            case Keys.Enter: case Keys.Space: GuiAccept(); return true;
            case Keys.Escape: case Keys.Back: CloseGui("Esc"); return true;
        }
        if(e.KeyCode==menuKey||(altMenuKey!=Keys.None&&e.KeyCode==altMenuKey)){ if(!menuHeld){ menuHeld=true; CloseGui("menu key"); } return true; }
        return false;
    }
    void GuiPad(long now){
        if(PAD.IS_USING_KEYBOARD_AND_MOUSE(0)||now<guiReadyAt){ guiHeldDir=0; return; }
        static bool Just(uint i)=>PAD.IS_DISABLED_CONTROL_JUST_PRESSED(0,i);
        if(Just(FeCancel)){ CloseGui("B"); return; }
        if(Just(FeAccept)){ GuiAccept(); return; }
        if(Just(FrontendLB)||Just(FeLeft)){ GuiStep(GuiCmd.TabLeft); return; }
        if(Just(FrontendRBTab)||Just(FeRight)){ GuiStep(GuiCmd.TabRight); return; }
        int dir=Just(FeUp)?-1:Just(FeDown)?1:0;
        if(dir!=0){ guiHeldDir=dir; guiRepeatAt=now+400; GuiStep(dir<0?GuiCmd.Up:GuiCmd.Down); return; }
        if(guiHeldDir==0) return;   // a hold counts only from a press seen here (the D-pad down that opened the panel doesn't scroll)
        if(!PAD.IS_DISABLED_CONTROL_PRESSED(0,guiHeldDir<0?FeUp:FeDown)) guiHeldDir=0;
        else if(now>=guiRepeatAt){ guiRepeatAt=now+110; GuiStep(guiHeldDir<0?GuiCmd.Up:GuiCmd.Down); }
    }
    string GuiBlocked(){
        if(HUD.IS_PAUSE_MENU_ACTIVE()) return "pause menu";
        int p=PLAYER.PLAYER_PED_ID();
        if(p==0||ENTITY.IS_ENTITY_DEAD(p)) return "player dead";
        if(Status<bool>("MissionProbe","InMissionScene")) return "mission scene";
        if(Status<bool>("PickList","IsOpen")) return "another Co-op menu";
        return null;
    }
    void GuiTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(!guiOpen){
            if(now<guiSuppressUntil) PAD.DISABLE_ALL_CONTROL_ACTIONS(0);
            if(guiListRow>=0&&now>=guiListAt){ int row=guiListRow; guiListRow=-1; OpenMenu(row); }
            return;
        }
        try{
            string why=GuiBlocked();
            if(why!=null){ CloseGui(why,false); return; }
            PAD.DISABLE_ALL_CONTROL_ACTIONS(0);
            if(CAM.IS_SCREEN_FADED_OUT()||CAM.IS_SCREEN_FADING_OUT()){   // a model swap's fade: hidden, back after it
                if(guiHiddenSince==0) guiHiddenSince=now;
                else if(now-guiHiddenSince>8000) CloseGui("screen transition",false);
                return;
            }
            guiHiddenSince=0;
            if(guiDirty||now>=guiRefreshAt) RefreshGui(now);
            GuiPad(now);
            if(guiOpen) DrawGui();
        }catch(Exception ex) when(Recoverable(ex)){
            guiOpen=false; gui=false;   // this session: the list (the ini keeps Graphic)
            try{ CoopUi.Centered(false); }catch(Exception f) when(Recoverable(f)){ }
            Log("Graphic menu error "+ex);
            Say("Graphic menu failed, the list is used: "+ex.GetBaseException().Message);
        }
    }

    static System.Drawing.Color C(int a,int r,int g,int b)=>System.Drawing.Color.FromArgb(a,r,g,b);
    // RDR2 menu look: near-black panels, off-white serif text, the game's red for the selection and the active tab.
    static readonly System.Drawing.Color GBg=C(228,10,10,10), GBand=C(232,24,22,21), GList=C(205,0,0,0), GRed=C(255,186,34,31),
        GSel=C(225,58,55,50), GInk=C(255,237,233,223), GWhite=C(255,255,255,255), GDim=C(255,150,145,135), GGold=C(255,214,174,72),
        GTile=C(230,40,38,35), GTileOn=C(240,150,28,26), GRule=C(220,90,85,78);
    const float GX=40f, GY=60f, GW=540f, GRowH=30f;
    static string WhoLabel(MenuState s)=>s.Who switch{Who.OnlineMan=>"Online man",Who.OnlineWoman=>"Online woman",
        Who.OlderJack=>"Jack (~14)",Who.Other=>"another character",_=>s.Who.ToString()}
        +(s.Who==Who.John&&s.OwnJohn?" (story)":"");
    void DrawGui(){
        var s=guiState; bool kb=PAD.IS_USING_KEYBOARD_AND_MOUSE(0);
        CoopUi.Centered(true);
        try{
            float y=GY;
            CoopUi.Box(GX,y,GW,46f,GBg);
            CoopUi.Text("JohnLook",GX+16f,y+4f,0.62f,GWhite,"$title");
            CoopUi.Text("Playing as "+WhoLabel(s),GX+GW-230f,y+15f,0.30f,GDim);
            y+=46f; CoopUi.Box(GX,y,GW,2f,GRed); y+=2f;

            CoopUi.Box(GX,y,GW,34f,GBand);
            CoopUi.Text(kb?"Q":"LB",GX+12f,y+8f,0.30f,GDim);
            CoopUi.Text(kb?"E":"RB",GX+GW-32f,y+8f,0.30f,GDim);
            float tw=(GW-92f)/MenuTabs.Names.Length;
            for(int i=0;i<MenuTabs.Names.Length;i++){
                float tx=GX+46f+i*tw; string n=MenuTabs.Names[i].ToUpperInvariant();
                CoopUi.Text(n,tx+Math.Max(4f,(tw-n.Length*8.4f)/2f),y+7f,0.34f,i==tab?GWhite:GDim,"$title");
                if(i==tab) CoopUi.Box(tx+8f,y+30f,tw-16f,3f,GRed);
            }
            y+=34f;

            const int columns=6;
            const float tileRowHeight=38f;
            int tileCount=MenuTabs.Characters.Count(c=>MenuTabs.ShowCharacter(c.who,s.OlderJackAvailable));
            int tileRows=(tileCount+columns-1)/columns;
            float tileBandHeight=tileRows*tileRowHeight+12f;
            CoopUi.Box(GX,y,GW,tileBandHeight,GBg);
            int cur=GuiModel.Tile(s.Who);
            float tile=(GW-24f-(columns-1)*6f)/columns;
            for(int i=0,k=0;i<GuiModel.Tiles.Length;i++){
                if(!MenuTabs.ShowCharacter(MenuTabs.Characters[i].who,s.OlderJackAvailable))continue;
                float tx=GX+12f+(k%columns)*(tile+6f);
                float ty=y+6f+(k/columns)*tileRowHeight;
                k++;
                string n=GuiModel.Tiles[i];
                CoopUi.Box(tx,ty,tile,32f,i==cur?GTileOn:GTile);
                if(i==cur) CoopUi.Box(tx,ty+29f,tile,3f,GWhite);
                CoopUi.Text(n,tx+Math.Max(3f,(tile-n.Length*7.6f)/2f),ty+7f,0.30f,i==cur?GWhite:GInk);
            }
            y+=tileBandHeight;

            int count=guiRows.Count, first=GuiModel.First(guiSel,count), shown=Math.Min(GuiModel.Visible,count);
            float listH=shown*GRowH+10f;
            CoopUi.Box(GX,y,GW,listH,GList);
            for(int k=0;k<shown;k++){
                int i=first+k; float ry=y+5f+k*GRowH; bool on=i==guiSel, note=guiActs[i]==null;
                var (text,tag)=GuiModel.Split(tab,guiRows[i].label);
                if(on){ CoopUi.Box(GX,ry,GW,GRowH,GSel); CoopUi.Box(GX,ry,4f,GRowH,GRed); }
                CoopUi.Text(GuiModel.Fit(text,tag.Length>0?46:62),GX+18f,ry+5f,0.35f,note?GDim:on?GWhite:GInk,"$body");
                if(tag.Length>0) CoopUi.Text(tag.ToUpperInvariant(),GX+GW-150f,ry+8f,0.28f,tag.Contains("empty")||tag=="Off"?GDim:GGold);
            }
            y+=listH;

            CoopUi.Box(GX,y,GW,1f,GRule);
            CoopUi.Box(GX,y+1f,GW,56f,GBand);
            var lines=GuiModel.Wrap(Preview(),68);
            for(int k=0;k<Math.Min(2,lines.Count);k++) CoopUi.Text(lines[k],GX+16f,y+8f+k*22f,0.30f,GInk);
            if(count>GuiModel.Visible) CoopUi.Text($"{guiSel+1}/{count}",GX+GW-60f,y+8f,0.28f,GDim);
            y+=57f;

            CoopUi.Box(GX,y,GW,30f,GBg);
            CoopUi.Text(kb?"Enter  Select     Esc  Back     Q / E  Tabs     Up / Down  Move"
                          :"A  Select     B  Back     LB / RB  Tabs     D-pad  Move",GX+16f,y+7f,0.29f,GDim);
        } finally { CoopUi.Centered(false); }
    }
    // The line under the list: the selected slot's file (pieces, ID, when saved), a note's full text, or the tab's hint.
    string Preview(){
        int key=tab*1000+guiSel;
        if(guiPreviewFor==key) return guiPreview;
        guiPreviewFor=key; guiPreview="";
        if(guiRows.Count==0) return guiPreview;
        var (label,id)=guiRows[guiSel];
        var (kind,n)=GuiModel.PreviewOf(id);
        uint worn=ENTITY.GET_ENTITY_MODEL(PLAYER.PLAYER_PED_ID());
        string path=kind switch{
            "john"=>Path.Combine(Root,n==1?"John.look":$"John-{n}.look"),
            "style"=>StyleSlotPath(n),
            "companion"=>Profile.CompanionName(worn)!=null?CompanionPath(worn,n):null,
            _=>null};
        if(path==null) return guiPreview=guiActs[guiSel]==null?label:MenuTabs.Hint(tab,guiState);
        if(!File.Exists(path)) return guiPreview=$"Slot {n} is empty. "+(kind=="style"?"Select it, then save the current hair & beard.":"Select it, then save the current outfit.");
        try{
            var a=Profile.Read(path);
            return guiPreview=$"Slot {n}: {a.Tags.Count} pieces, ID {a.Signature():X8}, saved {File.GetLastWriteTime(path).ToString("d MMM HH:mm",System.Globalization.CultureInfo.InvariantCulture)}";
        }catch(Exception ex) when(Recoverable(ex)){ return guiPreview=$"Slot {n} can't be read: {ex.GetBaseException().Message}"; }
    }

    void QueueOutfit(int selected) {
        pendingMenuAction=()=>{
            slot=selected;
            RunOutfitAction(false,false);
        };
    }

    void RunMenuAction(object sender,EventArgs e) {
        var action=pendingMenuAction;
        pendingMenuAction=null;
        action?.Invoke();
        if(action!=null&&guiOpen)guiDirty=true;   // the panel shows the action's result (it never closed)
        if(reopenRow<0||action==null)return;
        int row=reopenRow;
        reopenRow=-1;
        try {
            if(ourList==null||!ReferenceEquals(CurrentList(),ourList))return;   // closed with B/Esc, or another menu took over
        } catch(Exception ex) when(Recoverable(ex)) { Log("Menu refresh check: "+ex.GetBaseException().Message); return; }
        OpenMenu(row,true);   // same list replaced in place: labels show the action's result
    }
    static void Log(string msg) {
        try {
            Directory.CreateDirectory(Root);
            File.AppendAllText(Path.Combine(Root,"JohnLook.log"),DateTime.Now.ToString("s")+" "+msg+Environment.NewLine);
        } catch { }
    }
    static bool Recoverable(Exception ex) => ex.GetBaseException().GetType().Name!="ScriptAbortedException";
    static void Say(string msg) {
        Log(msg);
        try { RDR2.UI.Screen.DisplaySubtitle("JohnLook: "+msg); } catch(Exception ex) when(Recoverable(ex)) { }
    }
    bool coopChecked;
    long coopCheckAt;
    bool CheckCoopContract(long now){
        if(coopChecked||now<coopCheckAt)return coopChecked;
        try{
            var api=CoopContract.Current;
            coopChecked=true;
            // 1.6.4: the Co-op JohnLook talks to must be the one running (the same load context as JohnLook), not a second copy.
            try{
                var bound=typeof(RDR2Coop.Mod.CoopScript).Assembly;
                var ours=System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(JohnLook).Assembly);
                var copies=AppDomain.CurrentDomain.GetAssemblies().Count(a=>a.GetName().Name=="RDR2Coop");
                var boundCtx=System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(bound);
                if(copies>1||!ReferenceEquals(boundCtx,ours))
                    Log($"WARNING: {copies} copies of RDR2Coop are loaded; JohnLook uses the one in '{boundCtx?.Name}', JohnLook is in '{ours?.Name}'. Appear as, the menu and the repair will not see the running Co-op.");
                else Log($"Co-op {api.Version}: one copy, same load context ('{ours?.Name}')");
            }catch(Exception ex) when(Recoverable(ex)){ Log("Co-op copy check: "+ex.GetBaseException().Message); }
            if(api.Missing.Count>0)Log($"Co-op {api.Version} is incompatible with parts of JohnLook: {string.Join(", ",api.Missing)}");
            return true;
        }catch(Exception ex) when(Recoverable(ex)){
            if(coopCheckAt==0)Log("Co-op bindings unavailable: "+ex.GetBaseException().Message);
            coopCheckAt=now+5000;
            return false;
        }
    }
    static MethodInfo CoopMethod(string type,string name)=>CoopContract.Current.Find<MethodInfo>(type,name);
    static T Status<T>(string type,string name)=>(T)CoopContract.Current.Find<PropertyInfo>(type,name).GetValue(null);
    static Appearance Capture(int ped,bool trace=true) {
        int n=PED._GET_NUM_COMPONENTS_IN_PED(ped);
        if(n<5 || n>Appearance.MaxTags) throw new InvalidDataException("Unsupported piece count "+n);
        var a=(Appearance)CoopMethod("Looks","Capture").Invoke(null,new object[]{ped});
        Profile.Check(a);
        if(trace)Log($"read pieces={a.Tags.Count}/{n} ID={a.Signature():X8}");
        if(a.Tags.Count!=n) throw new InvalidDataException("Partial capture "+a.Tags.Count+"/"+n);
        return a;
    }
    static void Apply(int ped,Appearance a) {
        Profile.Check(a);
        if(PLAYER.PLAYER_PED_ID()!=ped || !ENTITY.DOES_ENTITY_EXIST(ped) || ENTITY.IS_ENTITY_DEAD(ped) || ENTITY.GET_ENTITY_MODEL(ped)!=a.Model ||
           !Status<bool>("SelfLook","Swapped")) throw new InvalidOperationException("Model changed");
        CoopMethod("Looks","Apply").Invoke(null,new object[]{ped,a});
    }
    static void ApplyNativeJohnFace(int ped,Appearance current,Appearance target){
        if(PLAYER.PLAYER_PED_ID()!=ped||ENTITY.GET_ENTITY_MODEL(ped)!=Profile.John||
           ENTITY.IS_ENTITY_DEAD(ped)||!Status<bool>("SelfLook","Swapped"))throw new InvalidOperationException("Model changed");
        var faceCategories=new HashSet<uint>();
        foreach(var t in current.Tags){ uint c=Known(t.Drawable); if(Face(c))faceCategories.Add(c); }
        foreach(var t in target.Tags){ uint c=Known(t.Drawable); if(Face(c))faceCategories.Add(c); }
        foreach(uint c in faceCategories)PED.REMOVE_TAG_FROM_META_PED(ped,c,0);
        foreach(var t in target.Tags)if(Face(Known(t.Drawable)))
            PED._SET_META_PED_TAG(ped,t.Drawable,t.Albedo,t.Normal,t.Material,t.Palette,t.Tint0,t.Tint1,t.Tint2);
        PED._UPDATE_PED_VARIATION(ped,false,true,true,true,false);
    }
    static int RequireJohn(bool capture) {
        int ped=PLAYER.PLAYER_PED_ID();
        if(ped==0 || !ENTITY.DOES_ENTITY_EXIST(ped) || ENTITY.IS_ENTITY_DEAD(ped) ||
           !PLAYER.IS_PLAYER_CONTROL_ON(PLAYER.PLAYER_ID()) || HUD.IS_PAUSE_MENU_ACTIVE() ||
           !CAM.IS_GAMEPLAY_CAM_RENDERING() || CAM.IS_SCREEN_FADED_OUT() || CAM.IS_SCREEN_FADING_OUT() ||
           !RepairState(PED.IS_PED_ON_MOUNT(ped)&&capture,PED.IS_PED_IN_ANY_VEHICLE(ped,false),PED.IS_PED_SWIMMING(ped),PED.IS_PED_RAGDOLL(ped),false) ||
           !RepairState(PED.IS_PED_ON_MOUNT(ped),false,false,false,repairOnHorse) ||
           Status<bool>("MissionProbe","InMissionScene") ||
           (Status<bool>("Activities","Busy")&&!Status<bool>("MissionProbe","StoryMission")))
             throw new InvalidOperationException("Poczekaj na koniec przerywnika lub aktywnosci i stan pieszo");
        uint model=ENTITY.GET_ENTITY_MODEL(ped);
        bool worn=Status<bool>("SelfLook","Swapped");
        uint story=Status<uint>("SelfLook","RealStoryModel");
        Log($"ped={ped} actual={model:X8} story={story:X8} swapped={worn}");
        if(model!=Profile.John || (capture ? (worn || story!=Profile.John) : (!worn || story!=Profile.Arthur)))
            throw new InvalidOperationException(capture ? "Wczytaj Johna z epilogu, Appear as puste" : "Arthur > Appear as > John Marston");
        return ped;
    }

    // ---- Charles and Sadie (Co-op Appear as): three outfit slots each, worn as the pieces were saved ----
    static uint WornCompanion() {
        int p=PLAYER.PLAYER_PED_ID();
        if(p==0 || !ENTITY.DOES_ENTITY_EXIST(p) || !Status<bool>("SelfLook","Swapped")) return 0;
        uint m=ENTITY.GET_ENTITY_MODEL(p);
        return Profile.CompanionName(m)!=null?m:0;
    }
    static string CompanionPath(uint model,int s)=>Path.Combine(Root,$"{Profile.CompanionName(model)}-{s}.look");
    void CompanionOutfit(uint model,int s,bool save) {
        long now=Environment.TickCount64;
        if(now-lastAction<1900) { Say("Poczekaj chwile po poprzedniej zmianie"); return; }
        lastAction=now;
        string name=Profile.CompanionName(model);
        try {
            int ped=PLAYER.PLAYER_PED_ID();
            if(WornCompanion()!=model || ENTITY.IS_ENTITY_DEAD(ped) || PED.IS_PED_ON_MOUNT(ped) || PED.IS_PED_IN_ANY_VEHICLE(ped,false) ||
               HUD.IS_PAUSE_MENU_ACTIVE() || Status<bool>("MissionProbe","InMissionScene"))
                throw new InvalidOperationException($"Stan pieszo jako {name} (Appear as)");
            Directory.CreateDirectory(Root);
            string path=CompanionPath(model,s);
            var original=Capture(ped);
            if(save){ Profile.Save(path,original); Say($"Zapisano stroj {name} {s}/3, czesci {original.Tags.Count}"); Log($"Companion save {name} {s} ID={original.Signature():X8}"); return; }
            if(!File.Exists(path)) throw new InvalidOperationException($"Stroj {name} {s}/3 pusty");
            var target=Profile.Read(path);
            if(SameAppearance(target,original)) { Say("Ten wyglad jest juz aktywny"); return; }
            Profile.Save(Path.Combine(Root,$"before-{name}-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".look"),original);
            try { Apply(ped,target); }
            catch(Exception ex) when(Recoverable(ex)) { try { Apply(ped,original); } catch(Exception f) when(Recoverable(f)) { Log("Companion rollback error "+f); } throw; }
            SelectLook(model,CoopOutfit());
            Say($"{name}: stroj {s}/3");
            Log($"Companion wear {name} {s} ID={target.Signature():X8}");
        } catch(Exception ex) when(Recoverable(ex)) { Say(ex.GetBaseException().Message); Log("Companion outfit: "+ex.GetBaseException().Message); }
    }

    // ---- Charles and Sadie on an Online body (prototype, 18 Dec): the companion's face and hair (and, optionally, skin)
    // on RDO clothes. The face is read from the companion model itself, with the game's category of every piece, so no
    // hash table is needed; the Online outfit's categories are read live the same way when merging.
    static readonly uint BodiesUpper=Profile.Joaat("bodies_upper"), BodiesLower=Profile.Joaat("bodies_lower");
    static string CompanionFacePath(uint companion)=>Path.Combine(Root,$"{Profile.CompanionName(companion)}.face");
    static string ActivePath(uint online)=>Path.Combine(Root,online==Profile.MpMale?"Online-man.companion":"Online-woman.companion");
    bool companionAuto=true, companionBody;

    // Pieces with the game's category of each (same index for both calls, so they line up).
    static unsafe (Appearance a,uint[] cats) CaptureCats(int ped){
        int n=PED._GET_NUM_COMPONENTS_IN_PED(ped);
        var a=new Appearance{Model=ENTITY.GET_ENTITY_MODEL(ped),Tags=new()};
        var cats=new List<uint>();
        for(int i=0;i<n&&a.Tags.Count<Appearance.MaxTags;i++){
            uint d=0,al=0,nm=0,mt=0,pal=0; int t0=0,t1=0,t2=0;
            if(!PED.GET_META_PED_ASSET_GUIDS(ped,i,&d,&al,&nm,&mt))continue;
            PED.GET_META_PED_ASSET_TINT(ped,i,&pal,&t0,&t1,&t2);
            a.Tags.Add(new MetaTag{Drawable=d,Albedo=al,Normal=nm,Material=mt,Palette=pal,Tint0=(byte)t0,Tint1=(byte)t1,Tint2=(byte)t2});
            uint known=Known(d);
            // 1.6.9: never the native category (_GET_PED_COMPONENT_CATEGORY_BY_INDEX lists the ped's categories, not one per piece):
            // a piece JohnLook knows by its hash (Known) or by its asset name (NamedCat: head, hair, eyes, body, ...), else clothes
            cats.Add(known!=0?known:NamedCat(a.Tags[a.Tags.Count-1]));
        }
        return (a,cats.ToArray());
    }
    static string TagLine(string who,uint cat,MetaTag t)=>$"TAG {who} cat={cat:X8} d={t.Drawable:X8} a={t.Albedo:X8} n={t.Normal:X8} m={t.Material:X8} p={t.Palette:X8} t={t.Tint0},{t.Tint1},{t.Tint2}";
    static bool CompanionPart(uint cat,bool body)=>Face(cat)||(body&&(cat==BodiesUpper||cat==BodiesLower));

    // The companion's pieces only (face, hair, beard; skin when `body`): exactly one head.
    static (Appearance face,uint[] cats) CompanionFace(Appearance a,uint[] cats,bool body){
        if(cats.Length!=a.Tags.Count) throw new InvalidDataException("Niezgodna lista kategorii");
        var f=new Appearance{Model=a.Model,Tags=new()}; var fc=new List<uint>();
        for(int i=0;i<cats.Length;i++) if(CompanionPart(cats[i],body)){f.Tags.Add(a.Tags[i]);fc.Add(cats[i]);}
        int heads=fc.Count(c=>c==Head);
        if(heads!=1) throw new InvalidDataException($"Wzorzec twarzy ma {heads} glow");
        return (f,fc.ToArray());
    }
    // Online clothes + companion face: the outfit's face pieces (and skin when `body`) are replaced by the companion's.
    static Appearance CompanionMerge(Appearance outfit,uint[] outfitCats,Appearance face,uint[] faceCats,bool body){
        if(outfitCats.Length!=outfit.Tags.Count||faceCats.Length!=face.Tags.Count) throw new InvalidDataException("Niezgodna lista kategorii");
        if(faceCats.Count(c=>c==Head)!=1) throw new InvalidDataException("Bledny wzorzec twarzy");
        int outfitHeads=outfitCats.Count(c=>c==Head);
        if(outfitHeads>1) throw new InvalidDataException($"Stroj ma {outfitHeads} glowy");
        bool haveBody=faceCats.Any(c=>c==BodiesUpper||c==BodiesLower);
        var b=new Appearance{Model=outfit.Model,Tags=new()};
        for(int i=0;i<outfitCats.Length;i++) if(!CompanionPart(outfitCats[i],body&&haveBody)) b.Tags.Add(outfit.Tags[i]);
        for(int i=0;i<faceCats.Length;i++) if(CompanionPart(faceCats[i],body)) b.Tags.Add(face.Tags[i]);
        var all=new List<uint>();
        for(int i=0;i<outfitCats.Length;i++) if(!CompanionPart(outfitCats[i],body&&haveBody)) all.Add(outfitCats[i]);
        for(int i=0;i<faceCats.Length;i++) if(CompanionPart(faceCats[i],body)) all.Add(faceCats[i]);
        int heads=all.Count(c=>c==Head), hair=all.Count(c=>c==Hair);
        if(heads!=1||hair>1) throw new InvalidDataException($"Scalenie da {heads} glowy i {hair} wlosy");
        Profile.Check(b); return b;
    }
    // Does the worn look already carry the companion's pieces?
    static bool CompanionOn(Appearance a,uint[] cats,Appearance face,uint[] faceCats,bool body){
        for(int j=0;j<faceCats.Length;j++){
            if(!CompanionPart(faceCats[j],body)) continue;
            bool found=false;
            for(int i=0;i<cats.Length&&!found;i++) found=cats[i]==faceCats[j]&&SameTag(a.Tags[i],face.Tags[j]);
            if(!found) return false;
        }
        return true;
    }
    static void SaveCats(string path,uint[] cats)=>File.WriteAllLines(path+".cats",cats.Select(c=>c.ToString("X8")));
    static uint[] ReadCats(string path)=>File.ReadAllLines(path+".cats").Where(l=>l.Trim()!="").Select(l=>Convert.ToUInt32(l.Trim(),16)).ToArray();

    static int OnlinePed(out uint online){
        online=0;
        int p=PLAYER.PLAYER_PED_ID();
        if(p==0||!ENTITY.DOES_ENTITY_EXIST(p)||ENTITY.IS_ENTITY_DEAD(p)||!Status<bool>("SelfLook","Swapped"))return 0;
        uint m=ENTITY.GET_ENTITY_MODEL(p);
        if(Profile.CompanionFor(m)==0)return 0;
        online=m; return p;
    }
    void CaptureCompanionFace(uint companion){
        string name=Profile.CompanionName(companion);
        try{
            int ped=PLAYER.PLAYER_PED_ID();
            if(WornCompanion()!=companion||PED.IS_PED_ON_MOUNT(ped)||HUD.IS_PAUSE_MENU_ACTIVE()) throw new InvalidOperationException($"Stan pieszo jako {name} (Appear as)");
            var (a,cats)=CaptureCats(ped);
            for(int i=0;i<cats.Length;i++) Log(TagLine(name,cats[i],a.Tags[i]));
            var (face,fc)=CompanionFace(a,cats,true);   // skin is kept in the file; using it is a menu choice
            Directory.CreateDirectory(Root);
            string path=CompanionFacePath(companion);
            Profile.Save(path,face); SaveCats(path,fc);
            Say($"Zapisano twarz {name}: {face.Tags.Count} czesci ({fc.Count(c=>c==BodiesUpper||c==BodiesLower)} skory)");
        }catch(Exception ex) when(Recoverable(ex)){ Say(ex.GetBaseException().Message); Log("Companion face capture: "+ex.GetBaseException().Message); }
    }
    void BeCompanion(uint online,bool on){
        try{
            if(!on){ if(File.Exists(ActivePath(online)))File.Delete(ActivePath(online)); Say("Wlasna twarz postaci Online"); return; }
            uint companion=Profile.CompanionFor(online);
            string path=CompanionFacePath(companion);
            if(!File.Exists(path)) throw new InvalidOperationException($"Najpierw: Appear as {Profile.CompanionName(companion)} > Capture face");
            File.WriteAllText(ActivePath(online),Profile.CompanionName(companion));
            ApplyCompanion(true);
        }catch(Exception ex) when(Recoverable(ex)){ Say(ex.GetBaseException().Message); Log("Companion on: "+ex.GetBaseException().Message); }
    }
    // Puts the companion's face on the worn Online outfit; `force` from the menu, else only when it's missing.
    bool ApplyCompanion(bool force){
        int ped=OnlinePed(out uint online);
        if(ped==0||!File.Exists(ActivePath(online))) return false;
        uint companion=Profile.CompanionFor(online);
        string name=Profile.CompanionName(companion), path=CompanionFacePath(companion);
        var face=Profile.Read(path); var fc=ReadCats(path);
        var (a,cats)=CaptureCats(ped);
        if(!force&&CompanionOn(a,cats,face,fc,CompanionSkin(online,companionBody))) return false;
        Appearance merged;
        try{ merged=CompanionMerge(a,cats,face,fc,CompanionSkin(online,companionBody)); }
        catch(InvalidDataException ex){ Log($"Companion merge refused ({name}): {ex.Message}"); throw; }
        for(int i=0;i<cats.Length;i++) Log(TagLine("outfit",cats[i],a.Tags[i]));
        Profile.Save(Path.Combine(Root,$"before-{name}-online-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".look"),a);
        Apply(ped,merged);
        Log($"Companion {name} on {(online==Profile.MpMale?"mp_male":"mp_female")}: {merged.Tags.Count} pieces, skin={(CompanionSkin(online,companionBody)?"companion":"online")}");
        if(force) Say($"{name}: twarz na stroju Online");
        return true;
    }
    long companionScanAt; uint companionBlocked;
    void CompanionTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(!companionAuto||now<companionScanAt||now-lastAction<2200) return;
        companionScanAt=now+1000;
        try{
            int ped=OnlinePed(out uint online);
            if(ped==0||!File.Exists(ActivePath(online))||inWardrobe||restoreLook!=null||!CanRepair(ped)) return;
            var sig=Looks(ped);
            if(sig==companionBlocked) return;
            companionBlocked=sig;   // one try per look: a refused merge isn't retried until the outfit changes
            if(ApplyCompanion(false)) companionBlocked=Looks(ped);
        }catch(Exception ex) when(Recoverable(ex)){ companionScanAt=now+5000; Log("Companion auto wait "+ex.GetBaseException().Message); }
    }
    static uint Looks(int ped)=>CaptureCats(ped).a.Signature();

    // ---- 1.5.14 Charles / Sadie in clothes not their own (1812c: a saddlebag outfit put Arthur's head and body on
    // Charles, broken limbs, sleeves sticking out). The user: an Online body with their face, or their own body back,
    // as JohnLook does for John. Co-op's own fix (its outfit back, SelfLook.ForeignDressTick) steps aside meanwhile.
    static string foreignMode="Online";
    uint foreignBlocked; long foreignAt; bool coopTold, coopTakenOver;
    // The head the game put on is not the captured companion's: the clothes came with someone else's head and body.
    static bool HeadChanged(Appearance a,uint[] cats,Appearance face,uint[] faceCats){
        uint want=0,have=0;
        for(int i=0;i<faceCats.Length;i++) if(faceCats[i]==Head) want=face.Tags[i].Drawable;
        for(int i=0;i<cats.Length;i++) if(cats[i]==Head){ if(have!=0) return true; have=a.Tags[i].Drawable; }
        return want!=0 && have!=want;
    }
    // "online": wear the Online body with the companion's face; "body": the companion's face and body over these
    // clothes; null: nothing (Co-op's own outfit fix, or no change).
    static string ForeignPlan(string mode,bool hasFace,bool headChanged,bool canOnline)=>
        !headChanged||!hasFace||mode=="Off"?null:mode=="Online"&&canOnline?"online":"body";
    void TellCoop(bool takenOver){
        if(coopTold&&coopTakenOver==takenOver) return;
        try{ var flag=CoopContract.Current.Find<PropertyInfo>("SelfLook","ForeignTakenOver",false);
             flag?.SetValue(null,takenOver); coopTold=true; coopTakenOver=takenOver;
             if(flag!=null)Log("Co-op foreign-clothes fix "+(takenOver?"handed to JohnLook":"back with Co-op")); }
        catch(Exception ex) when(Recoverable(ex)){ coopTold=true; coopTakenOver=takenOver; Log("Co-op foreign-clothes flag: "+ex.GetBaseException().Message+" (older Co-op: it may put the outfit back too)"); }
    }
    void ForeignTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(now<foreignAt) return;
        foreignAt=now+1000;
        try{
            uint companion=WornCompanion();
            string facePath=companion!=0?CompanionFacePath(companion):null;
            bool ours=companion!=0&&foreignMode!="Off"&&File.Exists(facePath);
            int me=PLAYER.PLAYER_PED_ID();   // 1.6.5: Jack (~14) too: JohnLook puts his outfit back and keeps the moustache choice
            bool jack=me!=0&&ENTITY.DOES_ENTITY_EXIST(me)&&JohnLookTakesForeign(ENTITY.GET_ENTITY_MODEL(me))&&Status<bool>("SelfLook","Swapped");
            TellCoop(ours||jack);
            if(!ours||now-lastAction<2200) return;
            int ped=PLAYER.PLAYER_PED_ID();
            if(inWardrobe||!CanRepair(ped)||restoreLook!=null) return;
            var (a,cats)=CaptureCats(ped);
            uint sig=a.Signature();
            if(sig==foreignBlocked) return;
            var face=Profile.Read(facePath); var fc=ReadCats(facePath);
            bool canOnline=false;
            try{ canOnline=!Status<bool>("OnlineWardrobe","NeedsRestart"); }catch(Exception ex) when(Recoverable(ex)){ Log("Online wardrobe state: "+ex.GetBaseException().Message); }
            string plan=ForeignPlan(foreignMode,true,HeadChanged(a,cats,face,fc),canOnline);
            if(plan==null) return;
            foreignBlocked=sig;   // one try per look
            string name=Profile.CompanionName(companion);
            for(int i=0;i<cats.Length;i++) Log(TagLine("foreign",cats[i],a.Tags[i]));
            Profile.Save(Path.Combine(Root,$"before-{name}-foreign-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".look"),a);
            lastAction=now;
            if(plan=="online"){
                uint online=companion==Profile.Charles?Profile.MpMale:Profile.MpFemale;
                File.WriteAllText(ActivePath(online),name);
                PlayAs(online==Profile.MpMale?"mp_male":"mp_female");
                Say($"{name}: these clothes need a player body: Online body with {name}'s face (F10 > Character for clothes)");
                Log($"Foreign clothes on {name}: Online body with the captured face");
                return;
            }
            var merged=CompanionMerge(a,cats,face,fc,true);
            Apply(ped,merged);
            foreignBlocked=Looks(ped);
            Say($"{name}: own face and body back under these clothes");
            Log($"Foreign clothes on {name}: face and body restored ({merged.Tags.Count} pieces)");
        }catch(Exception ex) when(Recoverable(ex)){
            foreignAt=now+5000;
            Log("Foreign clothes: "+ex.GetBaseException().Message+" (Co-op puts the outfit back)");
            TellCoop(false);
        }
    }
    static string ReadIni(string section,string key,string fallback){
        try{
            string path=Path.Combine(Root,"JohnLook.ini"); if(!File.Exists(path)) return fallback;
            bool inside=false;
            foreach(string raw in File.ReadLines(path)){
                string l=raw.Trim();
                if(l.StartsWith("[")&&l.EndsWith("]")){ inside=l.Equals("["+section+"]",StringComparison.OrdinalIgnoreCase); continue; }
                int eq=l.IndexOf('=');
                if(inside&&eq>0&&l.Substring(0,eq).Trim().Equals(key,StringComparison.OrdinalIgnoreCase))
                    return l.Substring(eq+1).Split(';')[0].Trim();
            }
        }catch(Exception ex) when(Recoverable(ex)){ Log("ini read: "+ex.GetBaseException().Message); }
        return fallback;
    }
    static void SaveIni(string section,string key,string value){
        try{
            string path=Path.Combine(Root,"JohnLook.ini");
            var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
            int at=-1,end=lines.Count; bool inside=false;
            for(int i=0;i<lines.Count;i++){
                string l=lines[i].Trim();
                if(l.StartsWith("[")&&l.EndsWith("]")){ if(inside){end=i;break;} inside=l.Equals("["+section+"]",StringComparison.OrdinalIgnoreCase); if(inside)at=i; continue; }
                int eq=l.IndexOf('=');
                if(inside&&eq>0&&l.Substring(0,eq).Trim().Equals(key,StringComparison.OrdinalIgnoreCase)){ lines[i]=key+"="+value; at=-2; break; }
            }
            if(at==-1){ lines.Add("["+section+"]"); lines.Add(key+"="+value); }
            else if(at>=0) lines.Insert(end,key+"="+value);
            Profile.SaveLines(path,lines);
        }catch(Exception ex) when(Recoverable(ex)){ Log("ini save: "+ex.GetBaseException().Message); }
    }

    // Preserve all non-facial tags including the shirt-matched torso and legs.
    const uint Head=0x378AD10C, Hair=0x864B03AE;
    static bool Face(uint c)=>c is Head or 0x864B03AE or 0xDE72533B or 0x96EDAE5C or 0xEA24B45E or 0xF87BA513
        or 0x0EAF8BBE or 0xB6B63737 or 0x15D3C7F2 or 0xECC8B25A or 0xF8016BCA;
    static bool ArthurHead(uint h)=>h is 0x5053A360 or 0x429A07ED or 0x7AB2781D or 0x47087FC1 or 0x5BECC55F;
    static bool PlayerJohn(uint h)=>h is 0xC266C5FA or 0xF7202F6C or 0xDDEFD068 or 0x94013C8C or 0x634FFAEF or 0x371067B3 or 0x094325B8;
    static bool AnyJohn(uint h)=>PlayerJohn(h)||h is 0x8A4F575C or 0x9892F3E3 or 0xCF7DE1B8 or 0xA5828DC2 or 0xCF62E176 or 0xA59F8DF0;
    static readonly string FacePath=Path.Combine(Root,"Motherhood.face");
    static readonly string NativeFacePath=Path.Combine(Root,"NativeJohn.face");
    static readonly string StylePath=Path.Combine(Root,"Style.face");
    static readonly string StartFacePath=Path.Combine(Root,"Start.face");
    static string StyleSlotPath(int s)=>Path.Combine(Root,$"Style-{s}.face");
    static void CheckFace(Appearance face){
        Profile.Check(face);
        if(face.Model!=Profile.John||face.Tags.Count>16 || face.Tags.FindAll(t=>PlayerJohn(t.Drawable)).Count!=1)
            throw new InvalidDataException("Bledny wzorzec twarzy");
        foreach(var t in face.Tags) if(!Face(Known(t.Drawable))) throw new InvalidDataException("Wzorzec zawiera ubranie");
    }
    // Priority: active style, then the Motherhood capture, then the native capture. A damaged file is skipped.
    static bool TryStoredFace(out Appearance face)=>TryStoredFace(new[]{StylePath,FacePath,NativeFacePath},Log,out face);
    static bool TryStoredFace(string[] paths,Action<string> log,out Appearance face){
        foreach(var p in paths){
            if(!File.Exists(p)) continue;
            try { var f=Profile.Read(p); CheckFace(f); face=f; return true; }
            catch(Exception ex) when(Recoverable(ex)) { log?.Invoke($"Skipping {Path.GetFileName(p)}: {ex.GetBaseException().Message}"); }
        }
        face=default; return false;
    }
    static string MergeInfo(Appearance outfit){
        int heads=0, uncategorised=0;
        foreach(var t in outfit.Tags){ uint c=Known(t.Drawable); if(c==Head)heads++; if(c==0)uncategorised++; }
        return $"Outfit merge: {outfit.Tags.Count} tags, {uncategorised} without category, {heads} known head(s)";
    }
    // Stored outfits may carry an NPC head or other hair; give them the active face in the same Apply.
    // Clothes have no category, so an outfit must name exactly one known head, otherwise an unmapped head would stay.
    static Appearance WithFace(Appearance outfit,Appearance face){
        var cats=new uint[outfit.Tags.Count];
        int heads=0;
        for(int i=0;i<cats.Length;i++){
            cats[i]=Known(outfit.Tags[i].Drawable);
            if(cats[i]==Head)heads++;
        }
        if(heads!=1) throw new InvalidDataException($"Stroj ma {heads} rozpoznanych glow; zakladam bez zmiany twarzy");
        return Merge(outfit,cats,face);
    }
    static uint Known(uint hash)=>hash switch {
        // Player and camp John hair, facial hair, eyes and head parts from local JMRP 3.57.
        0x9219553Bu or 0x805AB1BEu or 0x0E1F9971u or 0x21053F3Cu => 0x0EAF8BBEu,
        0x161C132Bu or 0xDFCF2692u or 0xF1894A06u or 0x75E35604u or 0x5527027Au or 0x6765A6F7u => 0x15D3C7F2u,
        0xC00E5857u or 0xD24FFCDAu or 0x9C68910Cu or 0xAEA33581u or 0x8BD0EFDDu or 0x1DBB139Bu => 0x15D3C7F2u,
        0xA1839C4Eu or 0xB9535997u or 0xCB24FD3Au or 0x24F8B0E4u or 0x36BF5471u or 0x747BCFE9u => 0x15D3C7F2u,
        0x457DAE59u or 0xFAECF949u or 0x4FB1A204u or 0x416D057Bu or 0x3316E8CFu or 0x3686EFAFu => 0x15D3C7F2u,
        0x4A221719u or 0x786CF3AEu or 0x2DFE5ED2u or 0x5B3E3951u or 0x85D78D6Fu or 0xB0E20518u => 0x15D3C7F2u,
        0xCAB138B6u or 0xF2010761u or 0x0CB83CCFu or 0xD674D049u or 0xE8E27524u or 0x33AB0AB4u => 0x15D3C7F2u,
        0x7AB67540u => 0x15D3C7F2u,
        0x8A4F575Cu or 0x9892F3E3u or 0xCF7DE1B8u or 0xA5828DC2u or 0xCF62E176u or 0xA59F8DF0u => 0x378AD10Cu,
        0xC266C5FAu or 0xF7202F6Cu or 0xDDEFD068u or 0x94013C8Cu or 0x634FFAEFu or 0x371067B3u => 0x378AD10Cu,
        0x094325B8u or 0x5053A360u or 0x429A07EDu or 0x7AB2781Du or 0x47087FC1u or 0x5BECC55Fu => 0x378AD10Cu,
        0x47D46AE9u or 0xDF04AF3Eu or 0xEADAC6EAu or 0xFBE7E904u or 0x0F448FC1u or 0x30E2D2FDu => 0x864B03AEu,
        0x404C71D0u or 0xC50A280Eu or 0xBF56FB99u or 0x4B775730u or 0x9DC1596Du or 0xD2D3C391u => 0x864B03AEu,
        0x258FB902u or 0x17E61DAFu or 0x5B8F4DECu or 0xFDDE92B0u or 0xA767BC3Bu or 0x92129191u => 0x864B03AEu,
        0x41A317BFu or 0x4F43B300u or 0x5D826117u or 0x52444A9Bu or 0xA4BD49ACu or 0x48F3921Eu => 0x864B03AEu,
        0x8A4ACD77u or 0x6C0190E5u or 0x745DF48Au or 0x61CDCF6Au or 0x1E6A5034u or 0x8ED6B103u => 0x864B03AEu,
        0x5C7E2D49u or 0xB13FD6CFu or 0xF6515F2Au or 0x69354550u or 0x1DDCA498u or 0x2B9E401Bu => 0x864B03AEu,
        0x16279C38u or 0x277E3EE5u or 0xE48E298Au or 0xFAEE564Au or 0x8ACE5519u or 0xC478C861u => 0x864B03AEu,
        0xC850A760u or 0xD4B24023u or 0xECE5DE45u or 0xFB2F7AD8u or 0x95F07D8Fu or 0x9F4F9049u => 0x864B03AEu,
        0x6FE297ADu or 0x821DBC23u or 0x68028803u or 0x273F067Du or 0x16959C1Cu or 0x1A48A382u => 0x864B03AEu,
        0x954FCB4Au or 0x7B1696D8u or 0x0E716D7Du or 0xFCBACA10u or 0xD6103822u or 0xC4C5158Cu => 0x864B03AEu,
        0x356DB804u or 0xDF308B8Bu or 0x4FE20948u or 0xC6FFF79Eu or 0xD6AE6AF2u or 0xE5ED53A8u => 0x864B03AEu,
        0xF5EA0060u or 0x0848A51Du or 0x54409754u or 0xEC3B4747u or 0xF1EDE32Du or 0x0396867Eu => 0x864B03AEu,
        0x16D6381Cu or 0x6A9E5FABu or 0x92D15AB2u or 0xEA0C8927u or 0x82D9429Eu or 0xB418251Bu => 0x864B03AEu,
        0x9B64E6E9u or 0xA9BD0399u or 0x295D149Au or 0x1B9DF90Cu or 0xB2C38D3Au or 0x1D0661BEu => 0x864B03AEu,
        0x1476A9EEu or 0x26164D2Du or 0x4499E096u or 0xD6678433u or 0x1A1EE52Au or 0x0BCCC886u => 0x864B03AEu,
        0x64C26AA7u or 0x76A80E72u or 0x6CE5D744u or 0x7B2073B9u or 0x127BCBE6u or 0x68C4F877u => 0x864B03AEu,
        0x0554EB04u or 0xAF95BF87u or 0x69B04BA3u or 0x5B71AF26u or 0xC500C68Du or 0x17736B71u => 0x864B03AEu,
        0x2130ED5Eu or 0x0FFA4AF1u or 0x7C6A4662u or 0xAA3521F7u or 0xACAA5D19u or 0x30DA6577u => 0x864B03AEu,
        0x3D2FB519u or 0xF363A182u or 0x69DB2623u or 0x582582B8u or 0x2E56A60Eu or 0x27FF9960u => 0x864B03AEu,
        0x26D0AF2Au or 0x15380BF9u or 0xCB31AB44u or 0x18DF46A2u or 0x917A2C47u or 0xA1E4CD20u => 0x864B03AEu,
        0xD40EEE6Eu or 0xC12848A1u or 0x9C574161u or 0x91F22C97u or 0x37C97416u or 0x5C74BD70u => 0x864B03AEu,
        0xC6060573u or 0x845023DFu or 0x47789999u => 0x96EDAE5Cu,
        0xF8192CD7u or 0xE7528B4Au or 0xF5E82889u or 0x1C9975EBu or 0x0D7DD7B4u or 0x3B1CB2E1u => 0xB6B63737u,
        0x2F999BDBu or 0x54EAE67Du or 0xAB86A00Fu or 0xA772BE09u or 0xB5CC5ABCu or 0xE8DCC0E0u => 0xB6B63737u,
        0x072BFD7Eu or 0xCC09873Au or 0xDA902447u or 0x3196524Eu or 0x500D8F3Cu or 0x58AA9CBEu => 0xB6B63737u,
        0xF1610869u or 0x038EACC4u or 0x4E9442CEu or 0x5FE6E573u or 0x4CC6BF33u or 0x970953B7u => 0xB6B63737u,
        0xA14D683Fu or 0x73928CCAu or 0x93DAB7E2u or 0x98B24B36u or 0xA5D4657Au or 0x341501FDu => 0xB6B63737u,
        0x6A156DF9u or 0xF7B5093Au or 0x059324F6u or 0x1318C001u or 0xC0F51BB3u or 0x8CD4B4DBu => 0xB6B63737u,
        0xB5D96305u => 0xDE72533Bu,
        0x7AD759DBu or 0xC715066Du or 0x3624490Bu => 0xEA24B45Eu,
        0x49A6F9CBu or 0x7DEA6251u or 0x103C06F6u or 0x683636E9u or 0x727E4B79u or 0xCAE17C06u => 0xECC8B25Au,
        0x55019080u or 0x8E9B837Bu or 0xB24AC789u or 0xE0E37AD6u or 0xCEBA5684u or 0x75092313u => 0xECC8B25Au,
        0x71D71CAFu or 0x77B9A880u or 0x6626855Au or 0x2C6991E1u or 0x9C7CF206u or 0xE3F38496u => 0xECC8B25Au,
        0x98638022u or 0x1EA38CA4u or 0x0C61E821u or 0xFD884A6Eu or 0xE43F17DCu or 0x61099173u => 0xECC8B25Au,
        0x235294F6u or 0x687A0AA9u or 0x7A38AE26u or 0xF6B5A71Eu or 0x2093FADAu or 0xB1659C7Fu => 0xECC8B25Au,
        0xBD1EB3F1u or 0x09744C77u or 0x134B6025u or 0x4F9257CEu or 0x1E00D578u or 0xFFAF917Du => 0xECC8B25Au,
        0x0D62ACE3u or 0xB64EFE81u or 0x88A7A333u or 0xD2E3B7AAu or 0xC5299C36u or 0x6003D1E8u => 0xECC8B25Au,
        0x51C6356Du or 0x2E975E70u or 0xCBFA1280u or 0x52581F3Au or 0x7C2A72DEu or 0x6DCDD625u => 0xECC8B25Au,
        0x07B609F7u or 0x89618D4Cu or 0x35ED72B1u or 0x1616C5A8u => 0xECC8B25Au,
        0xC06C8A05u or 0x2E2B6581u or 0x1AB6BE98u or 0xDC004130u or 0xE4912ED2u or 0x22BDB435u => 0xF87BA513u,
        _=>0
    };
    static uint[] Cats(int ped,Appearance a){
        if(PED._GET_NUM_COMPONENTS_IN_PED(ped)!=a.Tags.Count)throw new InvalidDataException("Model in transition");
        var c=new uint[a.Tags.Count];
        // The game's category list and Looks.Capture can enumerate in different orders.
        // Resolve by drawable, preserving unrecognised clothes and body components.
        for(int i=0;i<c.Length;i++)c[i]=Known(a.Tags[i].Drawable);
        return c;
    }
    static uint HeadOf(Appearance a,uint[] cats){
        uint h=0;
        for(int i=0;i<cats.Length;i++) if(cats[i]==Head){if(h!=0)return 0;h=a.Tags[i].Drawable;}
        return h;
    }
    static Appearance Pick(Appearance a,uint[] cats,bool face) {
        var b=new Appearance{Model=Profile.John,Tags=new()};
        for(int i=0;i<cats.Length;i++)if(Face(cats[i])==face)b.Tags.Add(a.Tags[i]);
        Profile.Check(b);
        return b;
    }
    static Appearance Merge(Appearance a,uint[] cats,Appearance face) {
        Profile.Check(a); Profile.Check(face);
        if(cats.Length!=a.Tags.Count||face.Tags.Count>16||face.Tags.FindAll(t=>PlayerJohn(t.Drawable)).Count!=1)
            throw new InvalidDataException("Bledny wzorzec twarzy");
        var b=Pick(a,cats,false);
        b.Tags.AddRange(face.Tags);
        int heads=0, hair=0;
        foreach(var t in b.Tags){ uint c=Known(t.Drawable); if(c==Head)heads++; else if(c==Hair)hair++; }
        if(heads!=1||hair>1) throw new InvalidDataException($"Scalenie da {heads} glowy i {hair} wlosy");
        Profile.Check(b); return b;
    }
    static bool SameTag(MetaTag a,MetaTag b)=>a.Drawable==b.Drawable&&a.Albedo==b.Albedo&&a.Normal==b.Normal&&
        a.Material==b.Material&&a.Palette==b.Palette&&a.Tint0==b.Tint0&&a.Tint1==b.Tint1&&a.Tint2==b.Tint2;
    static bool SameAppearance(Appearance a,Appearance b){
        if(a.Model!=b.Model||a.Tags==null||b.Tags==null||a.Tags.Count!=b.Tags.Count)return false;
        var used=new bool[b.Tags.Count];
        foreach(var tag in a.Tags){
            int i=0;
            while(i<used.Length && (used[i]||!SameTag(tag,b.Tags[i])))i++;
            if(i==used.Length)return false;
            used[i]=true;
        }
        return true;
    }
    // Co-op hashes each piece individually and sums them. RDR2 reorders pieces after Apply.
    static uint Fingerprint(Appearance a)=>a.Signature();
    static bool FaceMatches(Appearance current,uint[] cats,Appearance expected) {
        if(cats.Length!=current.Tags.Count)return false;
        int faceCount=0;for(int i=0;i<cats.Length;i++)if(Face(cats[i]))faceCount++;
        if(faceCount!=expected.Tags.Count)return false;
        var used=new bool[cats.Length];
        foreach(var tag in expected.Tags){
            bool found=false;
            for(int i=0;i<cats.Length;i++)if(!used[i]&&Face(cats[i])&&SameTag(current.Tags[i],tag)){used[i]=true;found=true;break;}
            if(!found)return false;
        }
        return true;
    }
    bool auto=true, hybridVerify;
    static readonly uint PlayerCamp=Profile.Joaat("player_camp"), PlayerWardrobe=Profile.Joaat("player_wardrobe");
    const uint OpenWheel=0xAC4BD4F1;   // INPUT_OPEN_WHEEL_MENU (weapon, item and horse tabs)
    const long NativeOutfitWindow=6000;
    static bool ScriptRunning(uint script)=>SCRIPTS.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH(script)>0;
    static int CoopOutfit()=>(int)CoopContract.Current.Find<FieldInfo>("SelfLook","_outfit").GetValue(null);
    // Keep Co-op-dependent metadata out of the script's instance fields.
    // 1.6.4: no field of a Co-op type anywhere in JohnLook, nested and compiler-made classes included (lambdas capturing an
    // Appearance or MetaTag make one). Co-op's loader reads JohnLook.dll's types before RDR2Coop.dll is loaded; a field of
    // the Appearance struct made it load a second RDR2Coop with its own statics (20 XII: Appear as empty, menu never drawn).
    // The dry test checks it. Boxed here: the property's signature is only read when the method runs.
    sealed class WornLook(Appearance outfit,uint[] categories) {
        readonly object outfit=outfit;
        public Appearance Outfit=>(Appearance)outfit;
        public readonly uint[] Categories=categories;
    }
    static bool HasTag(List<MetaTag> tags,MetaTag tag,bool garmentOnly){
        foreach(var t in tags) if(garmentOnly?SameGarment(t,tag):SameTag(t,tag)) return true;
        return false;
    }
    readonly Dictionary<(uint model,int preset),object> wornLooks=new();
    readonly HashSet<(uint model,int preset)> checkedLastLooks=new();
    (uint model,int preset)? selectedLook;
    object sampleLook,restoreLook;
    int observedPed,observedPreset,observedComponents,restoreAttempts;
    uint observedModel,observedNativeOutfit;
    uint rejectedLook;
    bool inCamp,mounted,inWardrobe,resetOutfit,repairOutfit,wheelHeld;
    long restoreUntil,nativeOutfitUntil,nativeHashSelectionUntil,captureAfter;
    uint wardrobeModel;
    int wardrobeRetries,wardrobeEntryPed,wardrobeSamplePed,wardrobeSampleCount,sadieRepairs,whistlePed;
    uint wardrobeSampleHash;
    long wardrobeUntil,wardrobeRetryAt,wardrobeSampleAt,sadieRepairAt;
    bool sadieFallback;
    object wardrobeBaseline,wardrobePreview;
    long scanAfter;
    string hybridBackup;
    static bool CanRepair(int p,bool requireRender=true)=>RepairBlocker(p,requireRender)==null;
    // 1.6.3: the same checks, naming the first that fails (the automatic repair logs why it waits: 20 XII it did nothing, silently).
    static string RepairBlocker(int p,bool requireRender=true){
        if(p==0||!ENTITY.DOES_ENTITY_EXIST(p)) return "no player ped";
        if(ENTITY.IS_ENTITY_DEAD(p)) return "player dead";
        if(!PLAYER.IS_PLAYER_CONTROL_ON(PLAYER.PLAYER_ID())) return "player control off";
        if(HUD.IS_PAUSE_MENU_ACTIVE()) return "pause menu";
        if(!CAM.IS_GAMEPLAY_CAM_RENDERING()) return "camera outside gameplay";
        if(CAM.IS_SCREEN_FADED_OUT()||CAM.IS_SCREEN_FADING_OUT()) return "screen fade";
        bool mounted=PED.IS_PED_ON_MOUNT(p), vehicle=PED.IS_PED_IN_ANY_VEHICLE(p,false), swimming=PED.IS_PED_SWIMMING(p), ragdoll=PED.IS_PED_RAGDOLL(p);
        if(!RepairState(mounted,vehicle,swimming,ragdoll,repairOnHorse))
            return vehicle?"in a vehicle":swimming?"swimming":ragdoll?"ragdoll":"on horseback ([Repair] OnHorse=No)";
        if(Status<bool>("MissionProbe","InMissionScene")) return "mission scene";
        if(Status<bool>("Activities","Busy")&&!Status<bool>("MissionProbe","StoryMission")) return "Co-op activity";
        if(requireRender&&!PED.IS_PED_READY_TO_RENDER(p)) return "player ped not ready to render";
        return null;
    }
    // ---- 1.6.3 diagnostics: why the automatic repair waits, and every change it reacts to ----
    string gateReason="start", gateLogged; long gateSince, gateLoggedAt;
    void Gate(string why){
        if(why==gateReason) return;
        long now=Environment.TickCount64;
        if(why==null){
            if(now-gateSince>=2000||gateReason=="start") Log($"Auto: watching{(gateReason=="start"?"":$" again (waited {(now-gateSince)/1000.0:0.0} s: {gateReason})")}");
            gateLogged=null;
        }else if(why!=gateLogged||now-gateLoggedAt>30000){ Log("Auto: waiting ("+why+")"); gateLogged=why; gateLoggedAt=now; }
        gateReason=why; gateSince=now;
    }
    static string ChangeLine(int ped0,int ped,uint m0,uint m,int p0,int p,bool camp0,bool camp,bool horse0,bool horse,bool wardrobe0,bool wardrobe){
        var parts=new List<string>();
        if(ped0!=ped) parts.Add($"ped {ped0}->{ped}");
        if(m0!=m) parts.Add($"model {m0:X8}->{m:X8}");
        if(p0!=p) parts.Add($"preset {p0+1}->{p+1}");
        if(camp0!=camp) parts.Add(camp?"camp set up":"camp packed");
        if(horse0!=horse) parts.Add(horse?"mounted":"dismounted");
        if(wardrobe0!=wardrobe) parts.Add(wardrobe?"wardrobe opened":"wardrobe closed");
        return "Change: "+string.Join(", ",parts);
    }
    // Arthur's head on PLAYER_THREE after a stable change outside the wardrobe and story missions: the game dressed us (saddlebag).
    static bool DressedByGame(uint model,uint head,bool resetOutfit,uint wardrobeModel,bool hasClothes,bool sameClothes,bool storyMission)=>
        model==Profile.John&&ArthurHead(head)&&!resetOutfit&&wardrobeModel==0&&hasClothes&&!sameClothes&&!storyMission;

    // ---- 1.6.3: the game put the story character back while Co-op Appear as names another one (20 XII: saddlebag -> Arthur,
    // John's voice and RDR1 animations). Co-op wears it again by itself unless its rapid-reset latch stopped it; after 3 s
    // JohnLook clears that latch through Co-op's selector (Want 0, then the model), up to 3 times until it stays on for 30 s.
    static bool NeedAppearAsAgain(uint wanted,uint current,uint story,bool swapped,bool scene,bool wardrobeOpen,int tries)=>
        wanted!=0&&Profile.ManagedModel(wanted)&&current!=0&&current!=wanted&&current==story&&!swapped&&!scene&&!wardrobeOpen&&tries<3;
    int appearAsTries; long appearAsAt, appearAsLostSince, appearAsOnSince;
    bool AppearAsLost(long now,int ped,uint model,bool managed,bool wardrobe){
        if(managed){
            appearAsLostSince=0;
            if(appearAsOnSince==0) appearAsOnSince=now;
            else if(now-appearAsOnSince>30000) appearAsTries=0;
            return false;
        }
        appearAsOnSince=0;
        if(wardrobeModel!=0||now<appearAsAt){ appearAsLostSince=0; return false; }   // the wardrobe has its own request
        uint wanted=WantedModel(), story=Status<uint>("SelfLook","RealStoryModel");
        bool scene=Status<bool>("MissionProbe","InMissionScene")||Status<bool>("MissionProbe","StoryMission");
        if(!NeedAppearAsAgain(wanted,model,story,false,scene,wardrobe,appearAsTries)||!CanRepair(ped)){ appearAsLostSince=0; return false; }
        if(appearAsLostSince==0){ appearAsLostSince=now; Log($"Appear as {wanted:X8} not worn: we are the story character {model:X8} (waiting 3 s for Co-op)"); return false; }
        if(now-appearAsLostSince<3000) return false;
        var want=CoopMethod("SelfLook","Want");
        want.Invoke(null,new object[]{0u});
        want.Invoke(null,new object[]{wanted});
        appearAsTries++; appearAsAt=now+4000; appearAsLostSince=0;
        resetOutfit=repairOutfit=true;   // the whole look follows on the new ped (face, hair, beard, body, last outfit)
        Log($"Appear as lost: asked Co-op to wear {wanted:X8} again (try {appearAsTries}/3)");
        return true;
    }

    // ---- 1.6.3: Arthur after coming back from another character (3e/3g: shaved or a hole in the beard). Co-op puts back the
    // look it kept when we left Arthur; 2.5 s later JohnLook compares, logs Arthur's face and beard pieces, and puts that
    // look on once more if pieces of it are missing.
    long arthurCheckAt; bool arthurChecked; uint dressedLogged;
    void ArthurReturnCheck(long now,int ped){
        if(arthurChecked||arthurCheckAt==0||now<arthurCheckAt) return;
        if(Status<bool>("SelfLook","Swapped")||!CanRepair(ped)) return;
        arthurChecked=true;
        try{
            var own=CoopStoryLook();
            var (current,cats)=CaptureCats(ped);
            for(int i=0;i<cats.Length;i++) if(Face(cats[i])) Log(TagLine("arthur",cats[i],current.Tags[i]));
            if(own.Tags==null||own.Tags.Count==0||own.Model!=Profile.Arthur){ Log($"Arthur: {current.Tags.Count} pieces; Co-op kept no Arthur look to compare"); return; }
            var missing=new List<MetaTag>();
            foreach(var t in own.Tags) if(!HasTag(current.Tags,t,false)) missing.Add(t);
            if(missing.Count==0){ Log($"Arthur: look matches the one Co-op kept ({current.Tags.Count} pieces, {cats.Count(Face)} face and beard)"); return; }
            foreach(var t in missing) Log(TagLine("arthur-missing",0,t));
            uint head=HeadOf(current,cats);
            bool sameHead=false; foreach(var t in own.Tags) sameHead|=t.Drawable==head;
            if(head==0||!sameHead){ Log($"Arthur: {missing.Count} pieces differ from the kept look and the head is another ({head:X8}): left as it is"); return; }
            CoopMethod("Looks","Apply").Invoke(null,new object[]{ped,own});
            lastAction=now;
            Log($"Arthur: {missing.Count} pieces of the look Co-op kept were missing (beard, hair?): put on again ({own.Tags.Count} pieces)");
        }catch(Exception ex) when(Recoverable(ex)){ Log("Arthur check: "+ex.GetBaseException().Message); }
    }
    static int SafePed(){
        int p=PLAYER.PLAYER_PED_ID();
        return CanRepair(p)&&ENTITY.GET_ENTITY_MODEL(p)==Profile.John&&Status<bool>("SelfLook","Swapped")?p:0;
    }
    static Appearance Clothing(Appearance outfit,uint[] cats)=>new Appearance{
        Model=outfit.Model, Tags=outfit.Tags.Where((tag,i)=>!CompanionPart(cats[i],true)).ToList()
    };
    static Appearance JohnBody(Appearance current,uint[] cats,Appearance face,Appearance reference,uint[] refCats,bool restoreSkin){
        CheckFace(face);
        var target=new Appearance{Model=Profile.John,Tags=new()};
        for(int i=0;i<cats.Length;i++)
            if(!CompanionPart(cats[i],restoreSkin))target.Tags.Add(current.Tags[i]);
        target.Tags.AddRange(face.Tags);
        if(restoreSkin)
            for(int i=0;i<refCats.Length;i++)
                if(refCats[i]==BodiesUpper||refCats[i]==BodiesLower)target.Tags.Add(reference.Tags[i]);
        Profile.Check(target);
        return target;
    }
    static Appearance JohnWithActiveFace(Appearance outfit,uint[] categories,Appearance face)=>
        categories==null?WithFace(outfit,face):JohnBody(outfit,categories,face,default,null,false);

    // ---- 1.6.5: John's own body (20 XII 01:40: holes in legs and belly after saddlebag outfits, saved looks with no
    // bodies_upper/bodies_lower at all). The saddlebag outfit has no John body; the reference look it was merged with had
    // lost it too. JohnLook now learns the body from a stable look with John's own head (Co-op's preset after loading, a
    // slot, the wardrobe), keeps it in JohnBody.look (+ .cats, the whole look: the file format wants 5+ pieces), and every
    // look it puts on John gets exactly that upper and lower body.
    static readonly string JohnBodyPath=Path.Combine(Root,"JohnBody.look");
    static bool IsBody(uint cat)=>cat==BodiesUpper||cat==BodiesLower;
    // The body pieces of a look: one upper and one lower, else nothing.
    static List<int> BodyIndexes(uint[] cats){
        var r=new List<int>(); int up=0, low=0;
        for(int i=0;i<cats.Length;i++){ if(cats[i]==BodiesUpper){up++;r.Add(i);} else if(cats[i]==BodiesLower){low++;r.Add(i);} }
        return up==1&&low==1?r:new List<int>();
    }
    // A look John's body can be learned from: PLAYER_THREE with John's own head and one upper and one lower body.
    static bool BodySource(uint model,uint head,uint[] cats)=>model==Profile.John&&AnyJohn(head)&&BodyIndexes(cats).Count==2;
    // target with every body piece (by the categories known for its drawables) replaced by the stored body's two pieces.
    static Appearance WithJohnBody(Appearance target,Dictionary<uint,uint> catOf,Appearance body,uint[] bodyCats,out int replaced){
        replaced=0;
        var idx=BodyIndexes(bodyCats);
        if(idx.Count!=2) return target;
        var b=new Appearance{Model=target.Model,Tags=new()};
        foreach(var t in target.Tags){
            uint c=catOf!=null&&catOf.TryGetValue(t.Drawable,out uint k)?k:Known(t.Drawable);
            if(IsBody(c)){ replaced++; continue; }
            b.Tags.Add(t);
        }
        foreach(int i in idx) b.Tags.Add(body.Tags[i]);
        Profile.Check(b);
        return b;
    }
    // ---- 1.6.6 John's legs and belly (20 XII 02:10). _GET_PED_COMPONENT_CATEGORY_BY_INDEX counts the categories a ped has,
    // not its meta-ped pieces: index i of GET_META_PED_ASSET_GUIDS got a random category (02:12 TAG: a garment as "head", a
    // garment as "hair", drawable hashes as categories), so swapping John's face took real clothes and body pieces off.
    // On John a piece now has a category only when JohnLook knows it: Known() for face parts, BodyCat() for the body.
    // Body pieces are told by their skin textures and meshes, all seen in the 20 XII logs or player_jack.ymt:
    internal const uint JohnUpperAb=0x79F4BBEE, JohnUpperNm=0x1759A86D, JohnUpperM=0x1F8E36F2;      // player_three_ms1_nude_upper_000_c0_000_ab/nm/m
    internal const uint ArthurUpperAb=0x4376B868, ArthurUpperNm=0x07F772D2, ArthurUpperM=0x746C2134; // player_zero_nude_upper_000_c0_000_ab/nm/m
    internal const uint ArthurLowerAb=0xDC8C527A, ArthurLowerNm=0x1DA1657F, ArthurLowerM=0x53C49D87; // player_zero_nude_lower_000_c0_000_ab/nm/m
    internal const uint JohnUpperMesh=0x74D9389E;   // cs_johnmarston_ms1_nude_upper_005 (Co-op's John preset)
    internal const uint PlayerLowerMesh=0x36B423ED; // player_zero_nude_lower_001 (saddlebag outfits on John)
    internal static uint BodyCat(MetaTag t){
        if(t.Albedo is JohnUpperAb or ArthurUpperAb||t.Normal is JohnUpperNm or ArthurUpperNm||t.Material is JohnUpperM or ArthurUpperM||
           t.Drawable is JohnUpperMesh or 0xAF8D1F43u) return BodiesUpper;
        if(t.Albedo==ArthurLowerAb||t.Normal==ArthurLowerNm||t.Material==ArthurLowerM||t.Drawable is PlayerLowerMesh or 0xE2527C43u or 0x2A8642ACu) return BodiesLower;
        return 0;
    }
    // ---- 1.6.9 categories by asset name. Story peds name their pieces <ped>_ms1_<part>_NNN (checked 20 XII on Charles's saved
    // look: cs_charlessmith_ms1_head_000, _hair_000, _eyes_000, _eye_cap_000, _eyebrows_000, _teeth_000, _nude_upper_002, ...),
    // player_jack's face comes from cs_mp_seth / cs_abemaclean / cs_mp_lee, RDO hair is hair_mr1_NNN. The hashes of every such
    // name are made once; a piece is a face part or body when its drawable (or, for body and head skins, its albedo) is one.
    static readonly Dictionary<uint,uint> NameCats=MakeNameCats();
    static Dictionary<uint,uint> MakeNameCats(){
        var d=new Dictionary<uint,uint>();
        var parts=new (string part,uint cat)[]{("head",Head),("hair",Hair),("eyes",0xEA24B45E),("eye_cap",0xF87BA513),("eyebrows",0x0EAF8BBE),
            ("eyelashes",0xDE72533B),("teeth",0x96EDAE5C),("beard",0x15D3C7F2),("beards_chin",0x15D3C7F2),("beards_chops",0xB6B63737),
            ("mustache",0xECC8B25A),("beards_mustache",0xECC8B25A),("beards_complete",0xF8016BCA),("nude_upper",BodiesUpper),("nude_lower",BodiesLower)};
        string[] peds={"cs_charlessmith","cs_mrsadler","cs_johnmarston","cs_mp_seth","cs_abemaclean","cs_mp_lee","cs_jackmarston_teen",
            "cs_famousgunslinger_04","player_three","player_zero","cs_hoseamatthews","cs_javierescuella","cs_dutch","cs_abigailroberts"};
        string[] sufs={"","_glove","_long_sleeve","_short_sleeve"};
        void Add(string name,uint cat){ uint h=Profile.Joaat(name); if(!d.ContainsKey(h)) d[h]=cat; }
        foreach(var p in peds) foreach(var sep in new[]{"_ms1_","_"}) foreach(var (part,cat) in parts) for(int i=0;i<20;i++){
            string n=$"{p}{sep}{part}_{i:D3}";
            bool body=cat==BodiesUpper||cat==BodiesLower;
            if(body) foreach(var s in sufs) Add(n+s,cat); else Add(n,cat);
            if(body||cat==Head) Add(n+"_c0_000_ab",cat);
        }
        for(int i=0;i<60;i++){ Add($"hair_mr1_{i:D3}",Hair); Add($"hair_fr1_{i:D3}",Hair); Add($"mp_stache_mr1_lbt_{i:D3}",0xECC8B25A); }
        // RDO bodies: head and body skins by tone (mp_head_mr1_sc08_c0_000_ab, ...)
        foreach(var g in new[]{"mr1","fr1"}) for(int s=1;s<=12;s++) for(int v=0;v<4;v++){
            Add($"mp_head_{g}_sc{s:D2}_c0_{v:D3}_ab",Head); Add($"mp_body_{g}_sc{s:D2}_c0_{v:D3}_ab",BodiesUpper);
        }
        return d;
    }
    internal static uint NamedCat(MetaTag t){
        if(NameCats.TryGetValue(t.Drawable,out uint c)) return c;
        uint b=BodyCat(t); if(b!=0) return b;
        if(NameCats.TryGetValue(t.Albedo,out c)&&(c==Head||c==BodiesUpper||c==BodiesLower)) return c;
        return 0;
    }

    // ---- 1.6.9 Jack (~14): his head does not follow the outfit (20 XII: a preset changed head, hair and beard). Every Jack look
    // gets the young head of player_jack_rancher_teen (head cs_mp_seth, eyes, lashes, eye cap, teeth: player_jack.ymt) with the
    // hair of Hair > Jack (short teen, or the long adult pair) and the moustache choice; the outfit only brings clothes.
    int jackHair=MenuTabs.ParseHair(ReadIni("Jack","Hair","0"));
    static MetaTag Tg(string d,string a,string n,string m,uint pal=0,byte t0=0,byte t1=0,byte t2=0)=>
        new MetaTag{Drawable=Hx(d),Albedo=Hx(a),Normal=Hx(n),Material=Hx(m),Palette=pal,Tint0=t0,Tint1=t1,Tint2=t2};
    static uint Hx(string s)=>s.StartsWith("0x")?Convert.ToUInt32(s.Substring(2),16):Profile.Joaat(s);
    internal static List<MetaTag> JackFaceTags(int hair){
        var l=new List<MetaTag>{
            Tg("cs_mp_seth_ms1_head_000","cs_famousgunslinger_04_ms1_coat_000_c0_000_ab","cs_famousgunslinger_04_ms1_coat_000_c0_000_nm","cs_famousgunslinger_04_ms1_coat_000_c0_000_m"),
            Tg("cs_mp_seth_ms1_eyes_000","cs_abemaclean_ms1_pants_000_c0_000_ab","eyes_gen_0000_c0_000_nm","eyes_gen_0000_c0_000_m"),
            Tg("cs_mp_lee_ms1_eyelashes_000","player_three_ms1_eyelashes_000_c0_000_ab","player_three_ms1_eyelashes_000_c0_000_nm","player_three_ms1_eyelashes_000_c0_000_m"),
            Tg("cs_mp_seth_ms1_eye_cap_000","eye_cap_gen_0000_c0_000_ab","eye_cap_gen_0000_c0_000_nm","eye_cap_gen_0000_c0_000_m"),
            Tg("0x47789999","0x7480EBA5","teeth_story_0000_c0_000_nm","teeth_story_0000_c0_000_m")};
        if(hair==1){
            l.Add(Tg("cs_johnmarston_ms1_hair_000","hair_gen_999_c0_999_ab","hair_gen_999_c0_999_nm","hair_gen_999_c0_999_m",0xDFB1F64C,20,17,22));
            l.Add(Tg("hair_mr1_017","hair_gen_999_c0_999_ab","hair_gen_999_c0_999_nm","hair_gen_999_c0_999_m",0xDFB1F64C,20,17,22));
        }else l.Add(Tg("cs_abemaclean_ms1_hair_000","hair_gen_999_c0_999_ab","hair_gen_999_c0_999_nm","hair_gen_999_c0_999_m",0xDFB1F64C,20,17,22));
        return l;
    }
    // The rancher_teen face shape (its <expressions>), put on after a look so the head stays young on every outfit.
    static readonly (int id,float value)[] JackTeenExpressions={(36277,-0.1f),(41478,-0.82f),(27779,-0.9f),(50460,-0.9f),(49787,-0.8f),(46032,-0.7f),(8420,-0.7f),(64834,-0.5f),(42067,-0.6f)};
    static readonly uint JackGloveBody=Profile.Joaat("player_three_ms1_nude_upper_000_glove"), PlayerGloveBody=Profile.Joaat("player_zero_nude_upper_000_glove");
    internal static Appearance JackHeadLook(Appearance a,int hair,int beard){
        var b=new Appearance{Model=a.Model,Tags=new()};
        foreach(var t0 in a.Tags){
            var t=t0;
            uint c=Known(t.Drawable); if(c==0) c=NamedCat(t);
            if(Face(c)||t.Drawable==JackStache) continue;
            // old poncho, Reyes rebels (20 XII: no forearms): the gloved John body of the mod has no forearms on Jack;
            // the other gloved outfits use player_zero's, so that one goes on, with the same skin
            if(t.Drawable==JackGloveBody) t.Drawable=PlayerGloveBody;
            b.Tags.Add(t);
        }
        foreach(var t in JackFaceTags(hair)) if(b.Tags.Count<Appearance.MaxTags) b.Tags.Add(t);
        if(beard>0&&b.Tags.Count<Appearance.MaxTags) b.Tags.Add(JackStacheTag(beard));
        return b;
    }
    static void JackExpressions(int ped){
        foreach(var (id,v) in JackTeenExpressions) PED._SET_CHAR_EXPRESSION(ped,id,v);
    }
    internal static uint[] JohnCats(Appearance a){
        var c=new uint[a.Tags.Count];
        for(int i=0;i<c.Length;i++){ uint k=Known(a.Tags[i].Drawable); c[i]=k!=0?k:BodyCat(a.Tags[i]); }
        return c;
    }
    // John's skin on every body piece, never a foreign mesh: the clothes come with the body mesh cut for them (a coat's
    // body has no arms, ...), so the mesh stays and the upper body gets John's skin textures. A missing upper or lower body
    // is always added: John's learned one, else the Co-op preset's upper mesh with John's skin and the player lower body.
    internal static Appearance JohnSkin(Appearance target,MetaTag? upper,MetaTag? lower,out string what){
        var b=new Appearance{Model=target.Model,Tags=new()};
        int ups=0, lows=0, reskinned=0;
        uint ab=upper?.Albedo??JohnUpperAb, nm=upper?.Normal??JohnUpperNm, m=upper?.Material??JohnUpperM;
        foreach(var t0 in target.Tags){
            var t=t0;
            uint c=BodyCat(t);
            if(c==BodiesUpper){
                ups++;
                if(t.Albedo!=ab||t.Normal!=nm||t.Material!=m){ t.Albedo=ab; t.Normal=nm; t.Material=m; reskinned++; }
            }else if(c==BodiesLower) lows++;
            b.Tags.Add(t);
        }
        var added=new List<string>();
        if(ups==0&&b.Tags.Count<Appearance.MaxTags){
            b.Tags.Add(upper??new MetaTag{Drawable=JohnUpperMesh,Albedo=JohnUpperAb,Normal=JohnUpperNm,Material=JohnUpperM});
            added.Add(upper.HasValue?"learned upper":"preset upper");
        }
        if(lows==0&&b.Tags.Count<Appearance.MaxTags){
            b.Tags.Add(lower??new MetaTag{Drawable=PlayerLowerMesh,Albedo=ArthurLowerAb,Normal=ArthurLowerNm,Material=ArthurLowerM});
            added.Add(lower.HasValue?"learned lower":"player lower");
        }
        what=reskinned==0&&added.Count==0?null:$"{reskinned} upper body piece(s) given John's skin{(added.Count>0?", added: "+string.Join(", ",added):"")}";
        return b;
    }
    static MetaTag? BodyTag(Appearance a,uint cat){ foreach(var t in a.Tags) if(BodyCat(t)==cat) return t; return null; }
    static bool HasCompleteJohnBody(Appearance a)=>BodyTag(a,BodiesUpper).HasValue&&BodyTag(a,BodiesLower).HasValue;
    // The surrogate pair is also present in good saddlebag captures. Only
    // reject a 1.6.6 reconstruction of the same original, incomplete outfit.
    static bool IsBadJohnMigration(Appearance candidate,Appearance original)=>candidate.Model==Profile.John&&
        original.Model==Profile.John&&!BodyTag(original,BodiesLower).HasValue&&
        candidate.Tags.Any(t=>t.Drawable==0xAF8D1F43u)&&candidate.Tags.Any(t=>t.Drawable==PlayerLowerMesh)&&
        SameAppearance(Clothing(candidate,JohnCats(candidate)),Clothing(original,JohnCats(original)));
    static void AddCats(Dictionary<uint,uint> map,Appearance a,uint[] cats){
        if(cats==null||a.Tags==null||cats.Length!=a.Tags.Count) return;
        for(int i=0;i<cats.Length;i++) if(cats[i]!=0&&!map.ContainsKey(a.Tags[i].Drawable)) map[a.Tags[i].Drawable]=cats[i];
    }
    WornLook johnBody; bool johnBodyRead, johnBodyMissingSaid;
    readonly HashSet<uint> appliedLooks=new();
    WornLook JohnBodyLook(){
        if(johnBodyRead) return johnBody;
        johnBodyRead=true;
        try{
            if(!File.Exists(JohnBodyPath)){ Log("John body: none learned yet (JohnBody.look)"); return null; }
            var a=Profile.Read(JohnBodyPath); var c=ReadCats(JohnBodyPath);
            if(a.Model!=Profile.John||!BodyTag(a,BodiesUpper).HasValue) throw new InvalidDataException("no John body in it");   // 1.6.6: by skin, not by the saved categories
            johnBody=new WornLook(a,c);
            Log($"John body loaded: JohnBody.look ID={a.Signature():X8}");
        }catch(Exception ex) when(Recoverable(ex)){ Log("John body ignored: "+ex.GetBaseException().Message); }
        return johnBody;
    }
    // 1.6.6: from any stable PLAYER_THREE look with John's own head and an upper body with John's skin (Co-op's preset after
    // loading: cs_johnmarston_ms1_nude_upper_005), never from a look JohnLook put on. A lower body is kept when there is one.
    void LearnJohnBody(uint model,Appearance current,uint[] cats){
        if(model!=Profile.John||!AnyJohn(HeadOf(current,cats))) return;
        var up=BodyTag(current,BodiesUpper);
        if(!up.HasValue||up.Value.Albedo!=JohnUpperAb) return;
        var low=BodyTag(current,BodiesLower);
        var have=JohnBodyLook();
        if(have!=null){
            var hu=BodyTag(have.Outfit,BodiesUpper); var hl=BodyTag(have.Outfit,BodiesLower);
            if(hu.HasValue&&SameTag(hu.Value,up.Value)&&(!low.HasValue||(hl.HasValue&&SameTag(hl.Value,low.Value)))) return;
        }
        try{
            var jc=JohnCats(current);
            Profile.Save(JohnBodyPath,current); SaveCats(JohnBodyPath,jc);
            johnBody=new WornLook(current,jc); johnBodyRead=true;
            Log($"John body learned: upper {up.Value.Drawable:X8}{(low.HasValue?$", lower {low.Value.Drawable:X8}":", no lower body in this look")} (head {HeadOf(current,cats):X8})");
        }catch(Exception ex) when(Recoverable(ex)){ Log("John body not saved: "+ex.GetBaseException().Message); }
    }
    void SelectLook(uint model,int preset){
        var key=(model,preset);
        wornLooks.Remove(key);
        checkedLastLooks.Add(key);
        selectedLook=key;
        sampleLook=restoreLook=null;
        resetOutfit=repairOutfit=false;
        rejectedLook=0;
    }
    static string LastLookPath(string root,uint model,int preset)=>Path.Combine(root,$"Last-{model:X8}-{preset}.look");
    WornLook LastLook((uint model,int preset) key){
        if(wornLooks.TryGetValue(key,out var stored))return (WornLook)stored;
        if(!checkedLastLooks.Add(key))return null;
        string path=LastLookPath(Root,key.model,key.preset);
        if(!File.Exists(path)){ Log($"Last outfit: none saved for {key.model:X8} preset {key.preset+1} ({Path.GetFileName(path)})"); return null; }
        try {
            var outfit=Profile.Read(path);
            if(outfit.Model!=key.model)throw new InvalidDataException("Model mismatch");
            if(!LastLookAllowed(key.model,outfit)){   // 1.6.5: 20 XII the saddlebag outfit was saved as Jack's and Charles's last outfit
                File.Move(path,path+".bad",true); if(File.Exists(path+".cats"))File.Move(path+".cats",path+".cats.bad",true);
                Log($"Last outfit {Path.GetFileName(path)} set aside as .bad: it has Arthur's head on {key.model:X8} (saddlebag clothes)");
                return null;
            }
            // 1.6.3: the categories saved with it (.cats) let John's own body go back under game clothes after a restart.
            uint[] cats=null;
            try{ if(File.Exists(path+".cats")){ var c=ReadCats(path); if(c.Length==outfit.Tags.Count)cats=c; } }
            catch(Exception ex) when(Recoverable(ex)){ Log($"Last outfit categories ignored: {ex.GetBaseException().Message}"); }
            if(key.model==Profile.John){   // 1.6.6: saved categories came from the native's random list; the body is always there
                var bu=JohnBodyLook();
                string what=null;
                var fixedLook=HasCompleteJohnBody(outfit)?outfit:
                    JohnSkin(outfit,bu!=null?BodyTag(bu.Outfit,BodiesUpper):null,bu!=null?BodyTag(bu.Outfit,BodiesLower):null,out what);
                var legacy=path+".before-166";
                bool failedMigration=false;
                if(File.Exists(legacy)){
                    try{ failedMigration=IsBadJohnMigration(fixedLook,Profile.Read(legacy)); }
                    catch(Exception ex) when(Recoverable(ex)){ Log($"Old John outfit backup ignored: {ex.GetBaseException().Message}"); }
                }
                if(failedMigration){
                    Log($"Last outfit {Path.GetFileName(path)} left on disk: the saved body pair failed in game. Using John's native preset.");
                    return null;
                }
                cats=JohnCats(fixedLook);
                if(what!=null){
                    try{ File.Copy(path,path+".before-166",true); Profile.Save(path,fixedLook); SaveCats(path,cats); }
                    catch(Exception ex) when(Recoverable(ex)){ Log("Last outfit repair not saved: "+ex.GetBaseException().Message); }
                    Log($"Last outfit {Path.GetFileName(path)} repaired: {what} ({outfit.Tags.Count} -> {fixedLook.Tags.Count} pieces; old file kept as .before-166)");
                    outfit=fixedLook;
                }else{ try{ SaveCats(path,cats); }catch(Exception ex) when(Recoverable(ex)){ Log("Last outfit categories not rewritten: "+ex.GetBaseException().Message); } }
            }
            var look=new WornLook(outfit,cats);
            wornLooks[key]=look;
            Log($"Last outfit loaded: {Path.GetFileName(path)}, ID={outfit.Signature():X8}, pieces={outfit.Tags.Count}, categories={(cats!=null?"yes":"no")}");
            return look;
        }catch(Exception ex) when(Recoverable(ex)){
            Log($"Last outfit ignored ({Path.GetFileName(path)}): {ex.GetBaseException().Message}");
            return null;
        }
    }
    static uint WantedModel(){
        string value=Status<string>("SettingsTab","AppearAs");
        return string.IsNullOrEmpty(value)?0:Profile.Joaat(value);
    }
    static Appearance CoopStoryLook()=>(Appearance)CoopContract.Current.Find<FieldInfo>("SelfLook","_ownLook").GetValue(null);
    static bool RetryWardrobeModel(uint wanted,uint current,uint story,bool scene,int retries)=>
        wanted!=0&&wanted!=current&&current==story&&!scene&&retries<2;
    static bool SameGarment(MetaTag a,MetaTag b)=>a.Drawable==b.Drawable&&a.Albedo==b.Albedo&&a.Normal==b.Normal;
    static bool ConfirmWardrobeOutfit(Appearance entry,Appearance preview,Appearance story,uint[] categories){
        if(entry.Model!=preview.Model||story.Model!=preview.Model||entry.Tags==null||story.Tags==null||
           preview.Tags==null||preview.Tags.Count!=categories.Length||SameAppearance(entry,story))return false;
        var clothes=new List<MetaTag>();
        for(int i=0;i<categories.Length;i++) if(categories[i]!=0&&!CompanionPart(categories[i],true)) clothes.Add(preview.Tags[i]);
        if(clothes.Count==0)return false;
        if(SameAppearance(story,preview))return true;
        // The accepted story outfit can pick up dirt, another face or a different material during the swap.
        // Require a changed garment to survive the return so a cancelled preview is never treated as a selection.
        // (Loops, not lambdas: a lambda capturing these would put a Co-op struct in a field, see WornLook.)
        bool changed=false;
        foreach(var p in clothes){
            if(!HasTag(story.Tags,p,true)) return false;
            if(!HasTag(entry.Tags,p,true)||(!HasTag(entry.Tags,p,false)&&HasTag(story.Tags,p,false))) changed=true;
        }
        return changed;
    }
    void WheelTick(object sender,EventArgs e){
        if(observedPreset<0)return;
        bool held=PadHeld(OpenWheel);
        if(held||wheelHeld||PAD.IS_CONTROL_JUST_PRESSED(0,OpenWheel)||PAD.IS_DISABLED_CONTROL_JUST_PRESSED(0,OpenWheel)){
            long now=Environment.TickCount64;
            nativeOutfitUntil=now+NativeOutfitWindow;
            if(held!=wheelHeld)scanAfter=Math.Min(scanAfter,now);
        }
        wheelHeld=held;
    }
    static bool DropPendingRestore(bool newPedOrPreset,bool wardrobeChanged)=>newPedOrPreset||wardrobeChanged;
    static bool ConfirmNativeSelection(bool window,bool eligible,bool hasClothes,bool hasReferenceCategories,bool sameClothes,bool changedHash)=>
        window&&eligible&&hasClothes&&(hasReferenceCategories?!sameClothes:changedHash);
    void TrackWardrobe(long now,int ped,uint model,bool open){
        if(open&&!inWardrobe){
            uint wanted=WantedModel();
            wardrobeModel=Profile.ManagedModel(wanted)?wanted:0;
            wardrobeEntryPed=observedModel==wanted?observedPed:0;
            wardrobeRetries=0;
            wardrobeRetryAt=now+800;
            wardrobeBaseline=wardrobeModel==Profile.John?CoopStoryLook():null;
            wardrobePreview=null;
            wardrobeSampleAt=0;
        }else if(!open&&inWardrobe){
            wardrobeRetries=0;
            wardrobeRetryAt=now+500;
            wardrobeUntil=now+10000;
            wardrobeSampleAt=0;
            sadieRepairs=0;
            sadieRepairAt=wardrobeRetryAt;
            sadieFallback=false;
        }
        if(wardrobeModel==0)return;
        if((!open&&now>=wardrobeUntil)||WantedModel()!=wardrobeModel){
            wardrobeModel=0;
            wardrobeBaseline=wardrobePreview=null;
            return;
        }
        if(model==0||model==wardrobeModel||ENTITY.IS_ENTITY_DEAD(ped)||HUD.IS_PAUSE_MENU_ACTIVE()||
           CAM.IS_SCREEN_FADING_OUT()||CAM.IS_SCREEN_FADING_IN()||CAM.IS_SCREEN_FADED_OUT())return;
        uint story=Status<uint>("SelfLook","RealStoryModel");
        bool scene=Status<bool>("MissionProbe","InMissionScene")||Status<bool>("MissionProbe","StoryMission");
        if(model==story&&!scene&&wardrobeModel==Profile.John&&PED.IS_PED_READY_TO_RENDER(ped)){
            int count=PED._GET_NUM_COMPONENTS_IN_PED(ped);
            uint hash=PED._GET_PED_META_OUTFIT_HASH(ped);
            if(now>=wardrobeSampleAt||ped!=wardrobeSamplePed||count!=wardrobeSampleCount||hash!=wardrobeSampleHash){
                wardrobeSampleAt=now+1000;
                wardrobeSamplePed=ped; wardrobeSampleCount=count; wardrobeSampleHash=hash;
                var (outfit,cats)=CaptureCats(ped);
                if(outfit.Tags.Count==count&&ClothingPieces(cats)>0)
                    wardrobePreview=new WornLook(outfit,cats);
            }
        }
        if(open||now<wardrobeRetryAt||!CanRepair(ped)||!RetryWardrobeModel(wardrobeModel,model,story,scene,wardrobeRetries))return;
        // Clear Co-op's rapid-reset latch through its normal selector. Keep the configured model and preset.
        var want=CoopMethod("SelfLook","Want");
        want.Invoke(null,new object[]{0u});
        want.Invoke(null,new object[]{wardrobeModel});
        wardrobeRetries++;
        wardrobeRetryAt=now+1500;
        Log($"Wardrobe requested selected model {wardrobeModel:X8} after exit");
    }
    enum SadieRepair { None, SavedOutfit, NativeOutfit, DefaultOutfit, Visibility }
    static SadieRepair SadieRecovery(bool ready,bool dressed,bool hidden,bool saved,int preset,int presets,int attempts){
        if(ready&&dressed)return hidden?SadieRepair.Visibility:SadieRepair.None;
        if(attempts>=3)return SadieRepair.None;
        if(attempts==0&&saved)return SadieRepair.SavedOutfit;
        if(attempts==2&&preset!=0&&presets>0)return SadieRepair.DefaultOutfit;
        return SadieRepair.NativeOutfit;
    }
    bool RecoverSadie(long now,int ped,int preset,bool ready,bool dressed,WornLook known){
        if(!STREAMING.HAS_MODEL_LOADED(Profile.Sadie))return false;
        bool hidden=!ENTITY.IS_ENTITY_VISIBLE(ped)||ENTITY.GET_ENTITY_ALPHA(ped)==0;
        var action=SadieRecovery(ready,dressed,hidden,known!=null,preset,PED.GET_NUM_META_PED_OUTFITS(ped),sadieRepairs);
        if(action==SadieRepair.None)return false;
        if(action==SadieRepair.Visibility){
            ENTITY.SET_ENTITY_VISIBLE(ped,true);
            if(ENTITY.GET_ENTITY_ALPHA(ped)==0)ENTITY.RESET_ENTITY_ALPHA(ped);
            Log("Wardrobe: restored Sadie's visibility after her outfit became ready");
            return false;
        }
        if(now<sadieRepairAt)return false;
        sadieRepairs++;
        sadieRepairAt=now+950;
        scanAfter=sadieRepairAt;
        switch(action){
        case SadieRepair.SavedOutfit:
            Apply(ped,known.Outfit);
            break;
        case SadieRepair.NativeOutfit:
            CoopMethod("SelfLook","Redress").Invoke(null,null);
            break;
        case SadieRepair.DefaultOutfit:
            PED._EQUIP_META_PED_OUTFIT_PRESET(ped,0,false);
            PED._UPDATE_PED_VARIATION(ped,false,true,true,true,false);
            sadieFallback=true;
            resetOutfit=repairOutfit=false;
            selectedLook=null;
            break;
        }
        sampleLook=null;
        Log($"Wardrobe: Sadie recovery {action}, attempt {sadieRepairs}");
        return true;
    }
    static bool NeedsCharlesWhistle(uint model,bool swapped,int ped,int configuredPed)=>
        model==Profile.Charles&&swapped&&ped!=0&&ped!=configuredPed;
    void ConfigureCharlesWhistle(int ped){
        // Give the player ped a male whistle profile without replacing Charles's ambient dialogue.
        AUDIO._SET_VOFX_PED_VOICE(ped,CharlesWhistleVoice);
        AUDIO._SET_WHISTLE_CONFIG_FOR_PED(ped,"Ped.WhistlePitch",0.35f);
        AUDIO._SET_WHISTLE_CONFIG_FOR_PED(ped,"Ped.WhistleClarity",0.65f);
        AUDIO._SET_WHISTLE_CONFIG_FOR_PED(ped,"Ped.WhistleShape",1f);
        whistlePed=ped;
        Log($"Charles: configured player whistle on ped {ped}");
    }
    static readonly uint CharlesWhistleVoice=Profile.Joaat("VOFX_PLAYER_MALE01");
    const float OlderJackScale=0.96f;
    long jackScaleAt;
    int jackScaledPlayer;
    bool jackRemoteRegistryMissing,jackRemoteScaled;
    static bool JackScaleCandidate(uint model,bool alive,bool ready)=>model==Profile.OlderJack&&alive&&ready;
    static bool ScaleJack(int ped){
        if(ped==0||!ENTITY.DOES_ENTITY_EXIST(ped))return false;
        uint model=ENTITY.GET_ENTITY_MODEL(ped);
        if(model!=Profile.OlderJack||!JackScaleCandidate(model,!ENTITY.IS_ENTITY_DEAD(ped),PED.IS_PED_READY_TO_RENDER(ped)))return false;
        PED._SET_PED_SCALE(ped,OlderJackScale);
        return true;
    }
    void JackScaleTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(now<jackScaleAt||!CheckCoopContract(now))return;
        jackScaleAt=now+1000;
        try {
            if(!STREAMING.HAS_MODEL_LOADED(Profile.OlderJack)){
                jackScaledPlayer=0;
                jackRemoteScaled=false;
                return;
            }
            if(HUD.IS_PAUSE_MENU_ACTIVE()||CAM.IS_SCREEN_FADED_OUT()||
               Status<bool>("MissionProbe","InMissionScene"))return;
            int player=PLAYER.PLAYER_PED_ID();
            int scaledPlayer=ScaleJack(player)?player:0;
            if(scaledPlayer!=0&&scaledPlayer!=jackScaledPlayer)Log("Jack (~14): local player scale 0.96");
            jackScaledPlayer=scaledPlayer;
            // Both clients use the same fixed scale. Limit the remote pass to peds Co-op created.
            if(CoopContract.Current.Find<FieldInfo>("Peds","Ours",false)?.GetValue(null) is HashSet<int> coopPeds){
                bool scaled=false;
                foreach(int ped in coopPeds)
                    if(ped!=player)scaled|=ScaleJack(ped);
                if(scaled&&!jackRemoteScaled)Log("Jack (~14): Co-op stand-in scale 0.96");
                jackRemoteScaled=scaled;
            }else if(!jackRemoteRegistryMissing){
                jackRemoteRegistryMissing=true;
                Log("Jack (~14): this Co-op build does not expose its peds for partner scaling");
            }
        }catch(Exception ex) when(Recoverable(ex)){
            jackScaleAt=now+5000;
            Log("Jack (~14) scale: "+ex.GetBaseException().Message);
        }
    }
    static int PickJackPreset(int preferred,int count,ISet<int> empty){
        if(preferred>=0&&preferred<count&&!empty.Contains(preferred))return preferred;
        return MenuTabs.UsablePresets(count,empty).FirstOrDefault(-1);
    }
    bool ApplySavedJackPreset(long now,uint model,int preset){
        if(jackPresetUntil==0)return false;
        if(now>=jackPresetUntil||WantedModel()!=Profile.OlderJack){
            jackPresetUntil=0;
            return false;
        }
        if(model!=Profile.OlderJack)return false;
        int count=Status<int>("SelfLook","OutfitCount");
        if(count<=0)return false;
        jackPresetUntil=0;
        if(preset!=0)return false;   // Co-op already has an explicit non-default choice.
        int choice=PickJackPreset(savedJackPreset,count,EmptyPresetsFor(model));
        if(choice<0||choice==preset)return false;
        ChoosePreset(model,choice);
        return true;
    }
    void AutoTick(object sender,EventArgs e){
        long now=Environment.TickCount64;
        if(now<scanAfter||!CheckCoopContract(now))return;
        scanAfter=now+250;
        try{
            int ped=PLAYER.PLAYER_PED_ID();
            uint model=ped!=0&&ENTITY.DOES_ENTITY_EXIST(ped)?ENTITY.GET_ENTITY_MODEL(ped):0;
            bool camp=ScriptRunning(PlayerCamp);
            bool wardrobe=ScriptRunning(PlayerWardrobe);
            if(wardrobe||inWardrobe||wardrobeModel!=0)TrackWardrobe(now,ped,model,wardrobe);
            bool onHorse=model!=0&&PED.IS_PED_ON_MOUNT(ped);
            bool managed=Profile.ManagedModel(model)&&Status<bool>("SelfLook","Swapped");
            int preset=managed?CoopOutfit():-1;
            if(inWardrobe&&!wardrobe)nativeOutfitUntil=now+NativeOutfitWindow;
            if(managed&&model==observedModel&&observedPreset>=0&&preset!=observedPreset){
                SelectLook(model,preset);    // a new preset selected through either menu
                if(sadieFallback){
                    sadieFallback=false;
                    wardrobeModel=0;
                }
            }
            bool newPedOrPreset=ped!=observedPed||model!=observedModel||preset!=observedPreset;
            bool wardrobeChanged=wardrobe!=inWardrobe;
            if(newPedOrPreset||camp!=inCamp||onHorse!=mounted||wardrobeChanged){
                Log(ChangeLine(observedPed,ped,observedModel,model,observedPreset,preset,inCamp,camp,mounted,onHorse,inWardrobe,wardrobe)+
                    $" (swapped={managed||Status<bool>("SelfLook","Swapped")}, appear as {WantedModel():X8})");
                if(model==Profile.Arthur&&(model!=observedModel||ped!=observedPed)){ arthurCheckAt=now+2500; arthurChecked=false; }
                if(model==Profile.OlderJack&&model!=observedModel){   // 1.6.5: also after loading as Jack: the saved (young) outfit
                    savedJackPreset=ParseJackPreset(ReadIni("Jack","Preset",(MenuTabs.JackTeenPreset+1).ToString(CultureInfo.InvariantCulture)));
                    jackPresetUntil=now+10000; jackYoungSig=0;
                }
                if(ped!=observedPed&&observedPed!=0)WeaponsAfterSwap(observedPed,ped,model);
                foreignRedressAt=0; foreignRedresses=0; jackBeardTries=0;
                resetOutfit|=ped!=observedPed||model!=observedModel||camp!=inCamp||(inWardrobe&&!wardrobe);
                if(ped!=observedPed||model!=observedModel||camp!=inCamp||(inWardrobe&&!wardrobe))whistlePed=0;
                repairOutfit=true;
                captureAfter=0;
                if(DropPendingRestore(newPedOrPreset,wardrobeChanged)){
                    sampleLook=restoreLook=null;
                    nativeHashSelectionUntil=0;
                    if(newPedOrPreset)observedNativeOutfit=0;
                    if(selectedLook.HasValue&&selectedLook.Value!=(model,preset))selectedLook=null;
                }else if(restoreLook!=null)restoreUntil=Math.Max(restoreUntil,now+3200);
                else sampleLook=null;
                rejectedLook=0;
            }
            observedPed=ped; observedModel=model; observedPreset=preset; inCamp=camp; mounted=onHorse; inWardrobe=wardrobe;
            if(AppearAsLost(now,ped,model,managed,wardrobe))return;
            if(!managed&&model==Profile.Arthur)ArthurReturnCheck(now,ped);
            string gate=!managed?(model==0?"no player ped":!Profile.ManagedModel(model)?$"model {model:X8} not handled":"Co-op Appear as not worn")
                :model==Profile.John&&!auto?"automatic repair off":wardrobe?"wardrobe open":wheelHeld?"item wheel held"
                :verifyAt!=0||now-lastAction<2200?"":RepairBlocker(ped,false);
            if(gate!=null){
                if(gate.Length>0)Gate(gate);   // "" = a JohnLook action settling (not logged)
                if(restoreLook==null)sampleLook=null;
                return;
            }

            var key=(model,preset);
            bool ready=PED.IS_PED_READY_TO_RENDER(ped);
            bool recoveringSadie=model==Profile.Sadie&&wardrobeModel==model;
            int count=PED._GET_NUM_COMPONENTS_IN_PED(ped);
            if(recoveringSadie&&restoreLook==null&&(!ready||count<5)&&RecoverSadie(now,ped,preset,ready,false,LastLook(key)))return;
            if(!ready){ Gate("player ped not ready to render"); return; }
            Gate(null);
            if(jackPresetUntil!=0&&ApplySavedJackPreset(now,model,preset))return;
            if(NeedsCharlesWhistle(model,managed,ped,whistlePed))ConfigureCharlesWhistle(ped);

            uint nativeOutfit=PED._GET_PED_META_OUTFIT_HASH(ped);
            bool hashWindow=nativeOutfit!=0&&observedNativeOutfit!=0&&nativeOutfit!=observedNativeOutfit&&restoreLook==null&&
               (!resetOutfit||now<nativeOutfitUntil);
            if(observedNativeOutfit!=0&&nativeOutfit!=observedNativeOutfit)
                Log($"Native outfit hash {observedNativeOutfit:X8} -> {nativeOutfit:X8} on {model:X8} ({(hashWindow?"selection window open":restoreLook!=null?"JohnLook restoring":"after a ped, camp or wardrobe change")})");
            if(hashWindow){
                nativeOutfitUntil=now+NativeOutfitWindow;
                nativeHashSelectionUntil=nativeOutfitUntil;
            }
            bool piecesChanged=nativeOutfit!=observedNativeOutfit||count!=observedComponents;
            observedNativeOutfit=nativeOutfit; observedComponents=count;
            if(!piecesChanged&&now<captureAfter&&now>=nativeOutfitUntil&&restoreLook==null&&!repairOutfit&&selectedLook!=key)return;

            var (current,cats)=CaptureCats(ped);
            if(current.Tags.Count!=count){ Gate($"look read {current.Tags.Count} of {count} pieces"); return; }
            int clothesCount=NativeClothingPieces(model,cats);
            uint sig=Fingerprint(current);
            var known=LastLook(key);
            if(recoveringSadie&&restoreLook==null){
                if(RecoverSadie(now,ped,preset,true,ClothingPieces(cats)>0&&HeadOf(current,cats)!=0,known))return;
                if(sadieFallback){
                    captureAfter=now+1000;
                    return;
                }
            }
            bool outfitWindow=now<nativeOutfitUntil;
            bool sameClothes=known?.Categories!=null&&
                SameAppearance(Clothing(current,cats),Clothing(known.Outfit,known.Categories));
            bool sameJohnInWardrobe=model==Profile.John&&ped==wardrobeEntryPed&&wardrobePreview==null;
            bool nativeSelection=ConfirmNativeSelection(outfitWindow,wardrobeModel==0||sameJohnInWardrobe,
                clothesCount>0,known?.Categories!=null,sameClothes,now<nativeHashSelectionUntil);
            // 1.6.3: the saddlebag puts Arthur's outfit, head and body included, on PLAYER_THREE (20 XII: "Arthur", John's voice).
            // Co-op only ever dresses John with John's head, so Arthur's head on John after a stable change is the game dressing
            // us: a selection to keep (remembered as the last outfit), with John's face and body put back under the new clothes.
            uint wornHead=HeadOf(current,cats);
            if(!nativeSelection&&DressedByGame(model,wornHead,resetOutfit,wardrobeModel,clothesCount>0,sameClothes,
                   Status<bool>("MissionProbe","StoryMission"))&&
               sampleLook is WornLook seen&&SameAppearance(seen.Outfit,current)){
                nativeSelection=true;
                if(sig!=dressedLogged){ dressedLogged=sig; Log($"Game outfit with Arthur's head {wornHead:X8} on John (saddlebag?): taken as the new outfit, John's face and body back"); }
            }
            if(nativeSelection&&restoreLook is Appearance pending&&
               (sampleLook is WornLook before && !SameAppearance(Clothing(before.Outfit,before.Categories),Clothing(current,cats)))&&
               !SameAppearance(current,pending)) restoreLook=null;
            if(restoreLook is Appearance retry){
                bool matches=SameAppearance(current,retry);
                if(!matches&&restoreAttempts<5){
                    // Mounting and loading can hold player control past the original verification window.
                    restoreAttempts++;
                    restoreUntil=Math.Max(restoreUntil,now+700);
                    scanAfter=now+600;
                    Apply(ped,retry);
                    return;
                }
                if(now>=restoreUntil){
                    restoreLook=null;
                    if(!matches){
                        rejectedLook=sig;
                        if(selectedLook==key)selectedLook=null;
                        Log($"Full look did not settle on ped {ped}");
                        return;
                    }
                    resetOutfit=repairOutfit=false;
                    RememberLook(key,new WornLook(current,cats));
                }
                return;
            }
            if(sig==rejectedLook)return;
            var previous=sampleLook as WornLook;
            var sample=new WornLook(current,cats);
            sampleLook=sample;
            if(previous==null||!SameAppearance(previous.Outfit,current))return;
            if(model==Profile.John&&!appliedLooks.Contains(sig))LearnJohnBody(model,current,cats);   // never from a look JohnLook put on
            if(Profile.CompanionName(model)!=null&&!appliedLooks.Contains(sig))LearnCompanionFace(model,ped,current,cats);
            bool arthurOnOther=ArthurHead(HeadOf(current,cats))&&model!=Profile.Arthur;
            if(!arthurOnOther&&!TakesStoryClothes(model)){ foreignRedressAt=0; foreignRedresses=0; }
            if(model==Profile.OlderJack&&!arthurOnOther&&JackBeardStep(now,ped,current,sig))return;
            if((!resetOutfit||known==null)&&(current.Tags.Count<5||clothesCount==0))return;
            WornLook wardrobeClothes=null;
            if(wardrobeModel==model){
                if(model==Profile.John&&wardrobePreview is WornLook preview&&wardrobeBaseline is Appearance beforeWardrobe&&
                   ConfirmWardrobeOutfit(beforeWardrobe,preview.Outfit,CoopStoryLook(),preview.Categories))
                    wardrobeClothes=preview;
                wardrobePreview=null;
            }
            if(!repairOutfit&&selectedLook!=key&&known!=null&&SameAppearance(known.Outfit,current)){
                captureAfter=now+1000;
                return;
            }
            uint head=HeadOf(current,cats);
            bool foreignHead=ArthurHead(head)&&model!=Profile.Arthur;
            if(foreignHead&&Profile.CompanionName(model)!=null&&!resetOutfit&&foreignMode!="Off"&&File.Exists(CompanionFacePath(model))){
                // The companion's existing Body/Online mode handles a saddlebag outfit for the wrong body.
                if(nativeSelection)selectedLook=key;
                return;
            }
            if(foreignHead&&!TakesStoryClothes(model)&&ForeignOnCharacter(now,ped,model,preset))return;   // 1.6.5
            Appearance target=current;
            bool nativeJohnFace=false;
            bool useSavedJohnBody=false;
            if(wardrobeClothes!=null){
                var body=known?.Categories!=null?known:sample;
                var face=ReadOrCaptureNativeFace(ped,current,cats);
                target=JohnBody(wardrobeClothes.Outfit,wardrobeClothes.Categories,face,body.Outfit,body.Categories,false);   // 1.6.6: body meshes stay, JohnSkin gives the skin
                nativeSelection=true;
            }else if(resetOutfit&&known!=null&&!nativeSelection){
                target=known.Outfit;
                useSavedJohnBody=model==Profile.John&&HasCompleteJohnBody(target);
                // A cached full outfit can predate the selected hair and beard or even carry an NPC head.
                if(model==Profile.John&&TryStoredFace(out var activeFace)){
                    try{ target=JohnWithActiveFace(target,known.Categories,activeFace); }
                    catch(InvalidDataException ex){ Log("Cached John outfit: "+ex.Message); }
                }
            }else if(model==Profile.John){
                if(!cats.Contains(Head)){ Gate("John's look has no head piece the repair knows"); return; }
                var face=ReadOrCaptureNativeFace(ped,current,cats);
                target=JohnBody(current,cats,face,known?.Outfit??default,known?.Categories,false);   // 1.6.6 (was useSkin: a body mesh from other clothes)
                nativeJohnFace=true;
            }else if(known!=null&&(foreignHead||(sameClothes&&(repairOutfit||outfitWindow))))target=known.Outfit;
            else if(foreignHead)return;

            if(model==Profile.OlderJack&&JohnLookTakesForeign(model))target=JackHeadLook(target,jackHair,jackBeard);   // 1.6.5, 1.6.9 whole head
            Dictionary<uint,uint> catOf=null;
            if(model==Profile.John&&!nativeJohnFace){
                catOf=new Dictionary<uint,uint>();
                AddCats(catOf,current,cats);
                if(known!=null)AddCats(catOf,known.Outfit,known.Categories);
                if(wardrobeClothes!=null)AddCats(catOf,wardrobeClothes.Outfit,wardrobeClothes.Categories);
                // 1.6.6: John's skin on the look's own body meshes; a missing upper or lower body always added
                var storedBody=JohnBodyLook();
                MetaTag? learnedUp=storedBody!=null?BodyTag(storedBody.Outfit,BodiesUpper):null;
                MetaTag? learnedLow=storedBody!=null?BodyTag(storedBody.Outfit,BodiesLower):null;
                if(storedBody==null&&!johnBodyMissingSaid){ johnBodyMissingSaid=true; Log("John body: none learned yet; the built-in John skin and player lower body are used"); }
                if(!useSavedJohnBody){
                    target=JohnSkin(target,learnedUp,learnedLow,out string bodyWhat);
                    if(bodyWhat!=null)Log("John body under the look: "+bodyWhat);
                }
                foreach(var t in target.Tags){ uint bc=BodyCat(t); if(bc!=0)catOf[t.Drawable]=bc; }
            }

            if(nativeSelection){
                Log($"Outfit selection seen on {model:X8} preset {preset+1} ({(wardrobeClothes!=null?"wardrobe":now<nativeHashSelectionUntil?"outfit hash changed":outfitWindow?"wheel, wardrobe or hash window":"game outfit on John")}); it becomes the last outfit once it settles");
                selectedLook=key; nativeOutfitUntil=nativeHashSelectionUntil=0;
            }
            bool reapply=(repairOutfit&&known!=null)||nativeSelection;
            resetOutfit=repairOutfit=false;
            if(!reapply&&SameAppearance(current,target)){
                Profile.Check(current);
                RememberLook(key,sample);
                return;
            }
            if(nativeJohnFace){
                if(!SameAppearance(current,target))ApplyNativeJohnFace(ped,current,target);
                if(appliedLooks.Count>64)appliedLooks.Clear();
                appliedLooks.Add(Fingerprint(target));
                sampleLook=null;
                captureAfter=0;
                scanAfter=now+650;
                Log($"John face applied in place: outfit and body not rebuilt (ped {ped})");
                return;
            }
            restoreLook=target;
            restoreAttempts=1;
            restoreUntil=now+3200;
            scanAfter=now+600;
            Apply(ped,target);
            if(appliedLooks.Count>64)appliedLooks.Clear();
            appliedLooks.Add(Fingerprint(target));
            Log($"Full look applied: ped={ped}, model={model:X8}, preset={preset+1}, mounted={onHorse}, pieces={target.Tags.Count} (was {current.Tags.Count})");
            if(catOf!=null){   // 1.6.5: every piece with its category, before and after (bodies 0B3966C9 / 823687F5)
                for(int i=0;i<cats.Length;i++)Log(TagLine("before",cats[i],current.Tags[i]));
                foreach(var t in target.Tags)Log(TagLine("after",catOf.TryGetValue(t.Drawable,out uint c)?c:Known(t.Drawable),t));
            }
        }catch(Exception ex) when(Recoverable(ex)){
            scanAfter=now+1500;sampleLook=null;
            Log("Auto wait "+ex.GetBaseException().Message);
        }
    }
    void RememberLook((uint model,int preset) key,WornLook look){
        wornLooks[key]=look;
        if(selectedLook!=key)return;
        if(!LastLookAllowed(key.model,look.Outfit)){ selectedLook=null; Log($"Last outfit not saved for {key.model:X8}: Arthur's head (saddlebag clothes)"); return; }
        string path=LastLookPath(Root,key.model,key.preset);
        Profile.Save(path,look.Outfit);
        try{ if(look.Categories!=null&&look.Categories.Length==look.Outfit.Tags.Count)SaveCats(path,look.Categories); }
        catch(Exception ex) when(Recoverable(ex)){ Log("Last outfit categories not saved: "+ex.GetBaseException().Message); }
        selectedLook=null;
        Log($"Last outfit saved: {Path.GetFileName(path)}, ID={look.Outfit.Signature():X8}");
    }
    // First-run fallback: a stable PLAYER_THREE with a recognised player-John head can provide its own preset.
    // Preserve user customisation from Motherhood and refuse NPC/Arthur pieces on this player wardrobe.
    static Appearance ReadOrCaptureNativeFace(int ped,Appearance current,uint[] cats) {
        if(TryStoredFace(out var stored))return stored;
        if(!PlayerJohn(HeadOf(current,cats)))
            throw new InvalidOperationException("Potrzebny stabilny PLAYER_THREE z glowa Johna. Wybierz natywny stroj Appear as.");
        if(SafePed()!=ped || !SameAppearance(Capture(ped,false),current))
            throw new InvalidOperationException("Poczekaj na stabilny wyglad Johna");
        var face=Pick(current,cats,true);
        if(face.Tags.Count>16 || face.Tags.FindAll(t=>PlayerJohn(t.Drawable)).Count!=1)
            throw new InvalidDataException("Niepelny wyglad PLAYER_THREE");
        Directory.CreateDirectory(Root);
        Profile.Save(NativeFacePath,face);
        Log($"Captured appearance from PLAYER_THREE without a story save, face ID={face.Signature():X8}");
        return face;
    }
    void Fix(int p,Appearance original,uint[] cats,bool force){
        uint head=HeadOf(original,cats);
        if(!ArthurHead(head) && !AnyJohn(head))throw new InvalidOperationException("Nieznany model glowy");
        var face=ReadOrCaptureNativeFace(p,original,cats);
        var target=Merge(original,cats,face);
        if(FaceMatches(original,cats,face)){if(force)Say("Twarz juz zalozona");return;}
        if(SafePed()!=p || !SameAppearance(Capture(p,false),original))throw new InvalidOperationException("Poczekaj na stabilny stroj");
        string path=Path.Combine(Root,"wardrobe-"+Guid.NewGuid().ToString("N")+".look");
        Profile.Save(path,original);
        Log($"WARDROBE head={head:X8} from={original.Signature():X8} clothes={target.Tags.Count-face.Tags.Count} face={face.Tags.Count} target={target.Signature():X8} backup={Path.GetFileName(path)}");
        for(int i=0;i<cats.Length;i++)Log($"TAG {i} {original.Tags[i].Drawable:X8} {cats[i]:X8} {(Face(cats[i])?"face":"keep")}");
        try{Apply(p,target);}catch(Exception err) when(Recoverable(err)){
            auto=false;Apply(p,original);throw;
        }
        if(undo==null||undoPed!=p){undo=path;undoPed=p;}
        SelectLook(Profile.John,CoopOutfit());
        hybridVerify=true;hybridBackup=path;
        verifyAt=Environment.TickCount64+1400;verifyLook=target;verifySig=Fingerprint(target);verifyPed=p;
        lastAction=Environment.TickCount64;
        Say("Twarz Johna + wybrane ubrania");
    }
    void SaveStyle(int s){
        try{
            // Real John (barber on an epilogue save) or Arthur playing John in co-op.
            bool swapped=Status<bool>("SelfLook","Swapped");
            int p=RequireJohn(!swapped);var a=Capture(p);var cats=Cats(p,a);
            if(!PlayerJohn(HeadOf(a,cats)))throw new InvalidOperationException("Najpierw przywroc twarz Johna");
            var face=Pick(a,cats,true);
            CheckFace(face);
            Profile.Save(StyleSlotPath(s),face);
            styleSlot=s;
            Say($"Zapisano styl wlosow i zarostu {s}, ID {face.Signature():X8}");
        }catch(Exception ex) when(Recoverable(ex)){Say(ex.GetBaseException().Message);}
    }
    void UseStyle(int s){
        try{
            var face=Profile.Read(StyleSlotPath(s));
            CheckFace(face);
            Profile.Save(StylePath,face);
            styleSlot=s;
            Log($"Style {s} active ID={face.Signature():X8}");
            try { ApplyActiveFace(); }
            catch(Exception ex) when(Recoverable(ex)) { Say($"Styl {s} aktywny; zostanie nalozony pozniej ({ex.GetBaseException().Message})"); }
        }catch(Exception ex) when(Recoverable(ex)){Say(ex.GetBaseException().Message);}
    }
    void ClearStyle(){
        try{
            if(File.Exists(StylePath))File.Move(StylePath,StylePath+".bak",true);
            Log("Style cleared, story template active");
            ApplyActiveFace();
        }catch(Exception ex) when(Recoverable(ex)){Say(ex.GetBaseException().Message);}
    }
    void ApplyActiveFace(){
        if(verifyAt!=0){Say("Poczekaj na koniec poprzedniej zmiany");return;}
        int p=RequireJohn(false);var a=Capture(p);
        sampleLook=restoreLook=null;
        rejectedLook=0;
        Fix(p,a,Cats(p,a),true);
    }
    void Special(bool next){
        if(!next){
            auto=!auto;sampleLook=restoreLook=null;rejectedLook=0;
            Say("Auto John "+(auto?"ON":"OFF"));return;
        }
        try{
            if(verifyAt!=0||Environment.TickCount64-lastAction<1900)return;
            int p=RequireJohn(false);var a=Capture(p);
            Fix(p,a,Cats(p,a),true);
        }catch(Exception ex) when(Recoverable(ex)){Say(ex.GetBaseException().Message);}
    }

    void Down(object sender,KeyEventArgs e) {
        if(guiOpen && GuiKey(e)) return;
        if((e.KeyCode==Keys.Q||e.KeyCode==Keys.E||e.KeyCode==Keys.Left||e.KeyCode==Keys.Right) && !e.Control && !e.Alt && OurListOpen()){
            SwitchTab(e.KeyCode==Keys.Q||e.KeyCode==Keys.Left?-1:1);
            return;
        }
        if((e.KeyCode==menuKey||(altMenuKey!=Keys.None&&e.KeyCode==altMenuKey)) && !e.Control && !e.Shift && !e.Alt){
            if(!menuHeld){
                menuHeld=true;
                OpenMenu();
            }
            return;
        }
        if(e.Control && !e.Alt) {
            if(e.KeyCode==Keys.PageDown) {
                if(!advanceHeld) { advanceHeld=true; if(e.Shift) Special(true);else NextSlot(1); }
                return;
            }
            if(e.KeyCode==Keys.PageUp) {
                if(!backHeld) { backHeld=true; if(e.Shift) Special(false);else NextSlot(-1); }
                return;
            }
        }
        if(e.KeyCode!=Keys.F8 || held || e.Alt || (!e.Control && !e.Shift)) return;
        held=true;
        RunOutfitAction(e.Control && !e.Shift,e.Control && e.Shift);
    }

    void RunOutfitAction(bool capture,bool revert) {
        long now=Environment.TickCount64;
        if(now-lastAction<1900) { Say("Poczekaj chwile po poprzedniej zmianie"); return; }
        lastAction=now;
        try {
            Directory.CreateDirectory(Root);
            Log($"Outfit action slot={slot} capture={capture} revert={revert}");
            bool coopSave=capture&&Status<bool>("SelfLook","Swapped");
            int ped=RequireJohn(capture&&!coopSave);
            var original=Capture(ped);
            if(capture) {
                if(coopSave){
                    if(slot<3)throw new InvalidOperationException("W koop zapisuj tylko w slotach 3-5");
                    if(!AnyJohn(HeadOf(original,Cats(ped,original))))throw new InvalidOperationException("Najpierw przywroc twarz Johna");
                }
                Profile.Save(LookPath,original);
                string note="";
                if(slot==1&&!coopSave){
                    var cats=Cats(ped,original);
                    if(PlayerJohn(HeadOf(original,cats))){
                        Profile.Save(FacePath,Pick(original,cats,true));
                        if(File.Exists(StylePath))note=". Aktywny styl przeslania te twarz: Default hair & beard";
                    }
                }
                Say($"Zapisano stroj {slot}/5, czesci {original.Tags.Count}, ID {original.Signature():X8}{note}");
                return;
            }
            if(revert && (undo==null || undoPed!=ped)) throw new InvalidOperationException("Brak kopii dla tej postaci");
            if(!revert && !File.Exists(LookPath)) throw new InvalidOperationException($"Stroj {slot}/5 pusty. Najpierw zapisz Ctrl+F8");
            var target=Profile.Read(revert?undo:LookPath);
            if(!revert){
                try {
                    Log(MergeInfo(target));
                    if(TryStoredFace(out var face)){target=WithFace(target,face);Log($"Outfit {slot} with face ID={face.Signature():X8}");}
                } catch(Exception ex) when(Recoverable(ex)) { Log("Outfit face merge skipped: "+ex.GetBaseException().Message); }
            }
            if(SameAppearance(target,original)) { Say("Ten wyglad jest juz aktywny"); return; }
            var backup=Path.Combine(Root,"before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".look");
            Profile.Save(backup,original);
            Log("Backup "+Path.GetFileName(backup)+" ID "+original.Signature().ToString("X8"));
            bool newUndo=!revert && (undo==null || undoPed!=ped);
            try { Apply(ped,target); }
            catch(Exception ex) when(Recoverable(ex)) {
                Log("Apply error "+ex);
                try { Apply(ped,original); Log("Reapplied previous pieces"); } catch(Exception failure) when(Recoverable(failure)) { if(newUndo){undo=backup;undoPed=ped;} Log("Rollback error "+failure); }
                throw;
            }
            SelectLook(Profile.John,CoopOutfit());
            if(revert)undo=null;
            else if(newUndo){undo=backup;undoPed=ped;}
            hybridVerify=false;
            verifyAt=Environment.TickCount64+1400;
            verifyPed=ped;
            verifyLook=target;verifySig=Fingerprint(target);
            Say((revert?"Przywrocono":$"Stroj {slot}/5 zastosowany")+" ID "+verifySig.ToString("X8"));
        } catch(Exception ex) when(Recoverable(ex)) { Log("Refused/error "+ex); Say(ex.GetBaseException().Message); }
    }
    void Verify(object sender,EventArgs e) {
        if(verifyAt==0 || Environment.TickCount64<verifyAt) return;
        verifyAt=0;
        try {
            if(RequireJohn(false)!=verifyPed) { Log("Verification skipped, new ped");return; }
            var a=Capture(verifyPed);
            var actual=Fingerprint(a);
            bool ok=actual==verifySig&&SameAppearance(a,(Appearance)verifyLook);
            Log($"VERIFY {(ok?"MATCH":"DIFFERENT")} expected={verifySig:X8} got={actual:X8} pieces={a.Tags.Count}");
            if(hybridVerify){
                hybridVerify=false;
                if(!ok){
                    var safe=Profile.Read(hybridBackup);
                    // Do not replace a later outfit change with a stale snapshot.
                    if(a.Tags.Count<safe.Tags.Count-6 && SafePed()==verifyPed){
                        auto=false;Apply(verifyPed,safe);
                        Say("Auto OFF. Przywrocono poprzedni stroj");
                    }else{
                        // Skip this result to avoid repeatedly applying the same outfit.
                        // A new mission or wardrobe change can still trigger a repair.
                        rejectedLook=actual;sampleLook=null;
                        Log("Auto waiting for next change; outfit changed during verification");
                    }
                }
            } else if(!ok) {
                selectedLook=null;
                Say("Roznice w wygladzie. Sprawdz postac i log.");
            }
        } catch(Exception ex) when(Recoverable(ex)) { Log("Verification skipped "+ex); }
    }
}
}

