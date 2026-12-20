// Dry test for JohnLook pure logic against local .look/.face files. No game required.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using RDR2Coop.Net;

static class DryTest {
    static int fails;
    static void Check(bool ok,string name){ Console.WriteLine((ok?"PASS ":"FAIL ")+name); if(!ok)fails++; }

    // 1.5.13 tabs: tab -> rows for the character worn now (pure).
    static void TabTests(Assembly asm){
        var tabs=asm.GetType("Piec.MenuTabs",true); var stT=asm.GetType("Piec.MenuState",true); var whoT=asm.GetType("Piec.Who",true);
        object State(string who,Action<object> set=null){ var s=Activator.CreateInstance(stT,true); stT.GetField("Who").SetValue(s,Enum.Parse(whoT,who)); set?.Invoke(s); return s; }
        void F(object s,string f,object v)=>stT.GetField(f).SetValue(s,v);
        List<(string l,string id)> Rows(int tab,object s)=>((System.Collections.IEnumerable)tabs.GetMethod("Rows").Invoke(null,new[]{(object)tab,s}))
            .Cast<object>().Select(o=>{var x=(ITuple)o;return ((string)x[0],(string)x[1]);}).ToList();
        string Header(int t)=>(string)tabs.GetMethod("Header").Invoke(null,new object[]{t});
        int Step(int t,int by)=>(int)tabs.GetMethod("Step").Invoke(null,new object[]{t,by});
        Check(Header(0)=="[Character]  Outfits  Hair  Settings"&&Header(2)=="Character  Outfits  [Hair]  Settings","header marks the tab");
        Check(Step(0,-1)==3&&Step(3,1)==0&&Step(1,1)==2,"LB/RB wrap around the four tabs");
        var john=State("John",s=>{ ((bool[])stT.GetField("JohnSlots").GetValue(s))[1]=true; F(s,"Slot",2); });
        var c0=Rows(0,john);
        Check(c0.Count==10&&c0[1].l=="Play as John (now)"&&c0[0].id=="play:PLAYER_ZERO"&&c0[4].id=="play:mp_male","Character: ten choices (1.6.5: no epilogue boy Jack), John marked now");
        var olderJack=State("OlderJack",s=>{F(s,"OlderJackAvailable",true);F(s,"Presets",3);F(s,"EmptyPresets",new HashSet<int>{1});});
        Check(c0.All(r=>r.id!="play:player_jack")&&c0.All(r=>r.id!="play:CS_jackmarston_teen")&&
            Rows(0,olderJack).Contains(("Play as Jack (~14) (now)","play:player_jack"))&&
            Rows(1,olderJack).Select(r=>r.id).SequenceEqual(new[]{"preset:0","preset:2"}),
            "older Jack is offered only with his addon; the epilogue boy Jack is gone (1.6.5)");
        // 1.6.5 Jack (~14): the young rancher_teen outfit (13) first and default, all 14 listed, moustache choice in Hair.
        var jack14=State("OlderJack",s=>{F(s,"OlderJackAvailable",true);F(s,"Presets",14);F(s,"EmptyPresets",new HashSet<int>());F(s,"Preset",12);F(s,"JackBeard",1);});
        var jo=Rows(1,jack14);
        Check(jo.Count==14&&jo[0]==("Outfit 13: Rancher teen (young, default) (now)","preset:12")&&jo[1]==("Outfit 1: Default","preset:0")&&jo[13].id=="preset:13",
              "Jack (~14) outfits: all 14 variants, Rancher teen first, default and marked now");
        var jh=Rows(2,jack14);
        Check(jh.Count==5&&jh[0]==("Jack hair: short (young, default) (now)","jhair:0")&&jh[1].id=="jhair:1"&&jh[2]==("Jack: clean shaven (young, default)","jbeard:0")&&jh[3]==("Jack: moustache (now)","jbeard:1")&&jh[4].id=="jbeard:2",
              "Hair as Jack (~14): clean shaven by default, two moustaches of player_jack");
        Check((int)tabs.GetMethod("ParseBeard").Invoke(null,new object[]{"2"})==2&&(int)tabs.GetMethod("ParseBeard").Invoke(null,new object[]{"7"})==0&&
              (int)tabs.GetMethod("ParseBeard").Invoke(null,new object[]{""})==0,"Jack beard setting: 0-2, anything else clean shaven");
        var foreignJack=State("OlderJack",s=>{F(s,"OlderJackAvailable",true);F(s,"ForeignLook",true);});
        Check(Rows(0,foreignJack).Contains(("Play as Jack (~14) (now, in Arthur's clothes: select to fix)","play:player_jack")),
              "Character: Jack in Arthur's saddlebag clothes says so and stays selectable");
        var mappings=new[]{
            ("Hosea","CS_hoseamatthews",0x490733E8u),("Javier","CS_javierescuella",0x6DE3800Cu),
            ("Dutch","CS_dutch",0x73E82274u),("Abigail","CS_abigailroberts",0xEED46B48u)
        };
        var profile=asm.GetType("Piec.Profile");
        foreach(var (label,model,hash) in mappings){
            var state=State(label,s=>{F(s,"Presets",3);F(s,"EmptyPresets",new HashSet<int>{1});});
            Check((uint)profile.GetMethod("Joaat").Invoke(null,new object[]{model})==hash&&
                tabs.GetMethod("CharacterOf").Invoke(null,new object[]{hash}).ToString()==label&&
                (bool)profile.GetMethod("ManagedModel").Invoke(null,new object[]{hash})&&
                Rows(0,state).Contains(($"Play as {label} (now)","play:"+model))&&
                Rows(1,state).Select(r=>r.id).SequenceEqual(new[]{"preset:0","preset:2"}),
                $"Character + Outfits: {label} uses the right model and native preset list");
        }
        var o=Rows(1,john);
        Check(o[0]==("Wear outfit 1","wear:1")&&o[1]==("Outfit 2 (selected) is empty","slot:2")&&o.Any(r=>r.id=="face")&&o.Count==8,"Outfits as John: 5 slots, save, undo, face");
        Check(Rows(2,john).Count==5&&Rows(2,john)[0].id=="styleslot:1","Hair as John: 3 styles, save, default");
        var man=State("OnlineMan",s=>{F(s,"FaceCaptured",true);F(s,"CompanionActive",true);});
        var m0=Rows(0,man);
        Check(m0.Any(r=>r==("Be Charles: on (apply again)","be:on"))&&m0.Any(r=>r==("Stop being Charles","be:off"))&&m0.Any(r=>r.l=="Play as Online man (now)"),"Character as Online man: Be Charles on, Stop");
        Check(Rows(0,State("OnlineWoman")).Any(r=>r.id=="note"&&r.l.StartsWith("Be Sadie: face not captured")),"Online woman without Sadie's face: a note, no Be");
        Check(Rows(1,man).Single().id=="note"&&Rows(2,man).Single().id=="note","Online man: outfits in F10, no hair styles");
        var sadie=State("Sadie",s=>((bool[])stT.GetField("CompanionSlots").GetValue(s))[2]=true);
        var so=Rows(1,sadie);
        Check(so[0].id=="capture"&&so.Count==7&&so.Any(r=>r==("Wear Sadie outfit 2","cwear:2"))&&so.Any(r=>r.id=="csave:3"),"Outfits as Sadie: capture face + 3 slots");
        Check(!Rows(0,sadie).Any(r=>r.id.StartsWith("be:")),"Be rows only on an Online body");
        var dutch=State("Other",s=>F(s,"Presets",3));
        Check(Rows(1,dutch).Select(r=>r.id).SequenceEqual(new[]{"preset:0","preset:1","preset:2"}),"Outfits as another character: Co-op presets");
        Check(Rows(1,State("Arthur")).Single().id=="note","Arthur himself: no slots");
        var set=Rows(3,State("Arthur",s=>{F(s,"Auto",false);F(s,"Pad","L3+R3");}));
        Check(set.Select(r=>r.id).SequenceEqual(new[]{"auto","cauto","cskin","pad","foreign","gui"})&&set[0].l.EndsWith("Off")&&set[3].l=="Controller shortcut: L3+R3"&&set[5].l=="Menu style: List","Settings: face repair, companion face, skin, controller, foreign clothes, menu style");
        Check(Rows(3,State("Arthur",s=>F(s,"Graphic",true)))[5].l=="Menu style: Graphic","Settings: menu style shows Graphic");
        string Next(string v)=>(string)tabs.GetMethod("NextPad").Invoke(null,new object[]{v});
        Check(Next("DpadDown")=="RBDown"&&Next("No")=="DpadDown"&&Next("l3r3")=="No","controller shortcut cycles and wraps");
        uint J(string n)=>(uint)asm.GetType("Piec.Profile").GetMethod("Joaat").Invoke(null,new object[]{n});
        Check(J("INPUT_FRONTEND_RB")==0x17BEC168u,"LB/RB by name: INPUT_FRONTEND_RB matches 1.5.10's constant");
        Check(J("INPUT_FRONTEND_DOWN")==0x05CA7C52u&&J("INPUT_FRONTEND_SELECT")==0x171910DCu,"panel inputs by name: FRONTEND_DOWN and SELECT match the tested constants");
        for(int tab=0;tab<4;tab++) foreach(var w in Enum.GetNames(whoT)){ var r=Rows(tab,State(w)); if(r.Count==0||r.Any(x=>string.IsNullOrEmpty(x.l)||string.IsNullOrEmpty(x.id))){ Check(false,$"tab {tab} as {w}: rows"); return; } }
        Check(true,"every tab has rows for every character");
        // 1.5.15: empty Co-op preset outfits left out (John 25-32), and John's face repaired on horseback.
        System.Collections.IList Usable(int n,HashSet<int> e)=>(System.Collections.IList)tabs.GetMethod("UsablePresets").Invoke(null,new object[]{n,e});
        var johnEmpty=new HashSet<int>((int[])tabs.GetField("JohnEmptyDefault").GetValue(null));
        Check(johnEmpty.Count==8&&johnEmpty.Contains(24)&&johnEmpty.Contains(31)&&!johnEmpty.Contains(23),"John's empty presets by default: outfits 25-32");
        Check(Usable(32,johnEmpty).Count==24&&(int)Usable(32,johnEmpty)[23]==23,"32 presets for John: 24 listed, 1-24");
        Check(Usable(3,null).Count==3,"no list: every preset");
        var parsed=(HashSet<int>)tabs.GetMethod("ParseList").Invoke(null,new object[]{"25, 26,x,0,32"});
        Check(parsed.SetEquals(new[]{24,25,31})&&(string)tabs.GetMethod("FormatList").Invoke(null,new object[]{parsed})=="25,26,32","ini list: 1-based, bad entries skipped, round trip");
        var johnP=State("John",s=>{F(s,"Presets",32);F(s,"EmptyPresets",johnEmpty);});
        var jr=Rows(1,johnP).Where(r=>r.id.StartsWith("preset:")).ToList();
        Check(jr.Count==24&&jr[0]==("Story outfit 1 of 32","preset:0")&&!jr.Any(r=>r.id=="preset:24"),"Outfits as John: story outfits after the slots, 25-32 left out");
        var dutchE=State("Other",s=>{F(s,"Presets",3);F(s,"EmptyPresets",new HashSet<int>{1});});
        Check(Rows(1,dutchE).Select(r=>r.id).SequenceEqual(new[]{"preset:0","preset:2"}),"another character: a preset found empty is skipped");
        Check(Rows(1,State("Other",s=>{F(s,"Presets",1);F(s,"EmptyPresets",new HashSet<int>{0});})).Single().id=="note","all presets empty: a note");
        var jlT=asm.GetType("Piec.JohnLook",true); const BindingFlags SS=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        bool Rep(bool m,bool v,bool sw,bool rg,bool h)=>(bool)jlT.GetMethod("RepairState",SS).Invoke(null,new object[]{m,v,sw,rg,h});
        Check(Rep(true,false,false,false,true),"on horseback: John's face is repaired without getting off");
        Check(!Rep(true,false,false,false,false),"[Repair] OnHorse=No: waits for the ground");
        Check(Rep(false,false,false,false,true)&&!Rep(false,true,false,false,true)&&!Rep(false,false,true,false,true)&&!Rep(false,false,false,true,true),"on foot yes; wagon, swimming, ragdoll no");
        uint Jo(string n)=>(uint)asm.GetType("Piec.Profile").GetMethod("Joaat").Invoke(null,new object[]{n});
        int Clothes(uint[] c)=>(int)jlT.GetMethod("ClothingPieces",SS).Invoke(null,new object[]{c});
        Check(Clothes(new[]{0x378AD10Cu,0x864B03AEu,Jo("bodies_upper"),Jo("bodies_lower"),0xDE72533Bu})==0,"a preset of head, hair, body and eyes only: no clothes (empty)");
        Check(Clothes(new[]{0x378AD10Cu,Jo("bodies_upper"),Jo("shirts_full"),Jo("pants"),Jo("boots")})==3,"shirt, pants, boots: three clothing pieces");
        int NativeClothes(uint m,uint[] c)=>(int)jlT.GetMethod("NativeClothingPieces",SS).Invoke(null,new object[]{m,c});
        var saddleCategories=new[]{0x378AD10Cu,0x864B03AEu,Jo("bodies_upper"),0u,0u};
        Check(NativeClothes(0x00B69710u,saddleCategories)==2&&NativeClothes(0x0D7114C9u,saddleCategories)==2,
              "unknown garment tags count as clothes (1.6.10: no native categories for any model since 1.6.9)");
        GuiTests(asm,tabs,Rows,State);
    }

    // 1.5.14 graphic panel: the pure layout and navigation (GuiModel); drawing and pad reading need the game.
    static void GuiTests(Assembly asm,Type tabs,Func<int,object,List<(string l,string id)>> Rows,Func<string,Action<object>,object> State){
        var g=asm.GetType("Piec.GuiModel",true); var cmdT=asm.GetType("Piec.GuiCmd",true); var whoT=asm.GetType("Piec.Who",true);
        object M(string name,params object[] a)=>g.GetMethod(name).Invoke(null,a);
        (int,int) Step(int tab,int sel,int count,string c){ var t=(ITuple)M("Step",tab,sel,count,Enum.Parse(cmdT,c)); return ((int)t[0],(int)t[1]); }
        (string,string) Split(int tab,string l){ var t=(ITuple)M("Split",tab,l); return ((string)t[0],(string)t[1]); }
        (string,int) Prev(string id){ var t=(ITuple)M("PreviewOf",id); return ((string)t[0],(int)t[1]); }
        int First(int sel,int count)=>(int)M("First",sel,count,9);
        Check((bool)M("ParseGraphic","Graphic")&&(bool)M("ParseGraphic"," graphic   ; drawn")&&!(bool)M("ParseGraphic","List")&&!(bool)M("ParseGraphic",""),"Gui= reads Graphic (case and comment ignored), anything else is the list");
        Check(Step(1,0,8,"Up")==(1,7)&&Step(1,7,8,"Down")==(1,0)&&Step(1,3,8,"Down")==(1,4),"panel: Up/Down wrap inside the tab");
        Check(Step(0,5,8,"TabLeft")==(3,0)&&Step(3,2,4,"TabRight")==(0,0),"panel: LB/RB change the tab and go to its first row");
        Check(Step(2,0,0,"Down")==(2,0),"panel: an empty list doesn't divide by zero");
        Check(First(0,12)==0&&First(6,12)==2&&First(11,12)==3&&First(3,5)==0,"panel: the list scrolls with the selection in the middle");
        Check(Split(1,"Outfit 2 (selected) is empty")==("Outfit 2","selected, empty")&&Split(1,"Wear outfit 1 (selected)")==("Wear outfit 1","selected"),"panel: slot status on the right");
        Check(Split(0,"Play as John (now)")==("Play as John","now")&&Split(0,"Play as Sadie")==("Play as Sadie",""),"panel: the character worn now");
        Check(Split(3,"Companion skin on the Online body: Off (experimental)")==("Companion skin on the Online body (experimental)","Off")
              &&Split(3,"Controller shortcut: L3+R3")==("Controller shortcut","L3+R3")&&Split(3,"Menu style: Graphic")==("Menu style","Graphic"),"panel: a setting's value on the right");
        Check(Split(0,"Be Charles: face not captured yet (Play as Charles, Outfits > Capture face)").Item2=="","panel: a note on the Character tab keeps its text");
        Check(Prev("slot:2")==("john",2)&&Prev("wear:5")==("john",5)&&Prev("styleslot:3")==("style",3)&&Prev("csave:1")==("companion",1)&&Prev("play:mp_male").Item1==null&&Prev("note").Item1==null,"panel: which slot file a row previews");
        Check((int)M("Tile",Enum.Parse(whoT,"John"))==1&&(int)M("Tile",Enum.Parse(whoT,"OnlineWoman"))==5&&(int)M("Tile",Enum.Parse(whoT,"Other"))==-1
              &&((string[])g.GetField("Tiles").GetValue(null)).Length==((Array)tabs.GetField("Characters").GetValue(null)).Length,"panel: one tile per character, none for another one");
        Check((string)M("Fit","Hair & beard styles are John's",12)=="Hair & be..."&&(string)M("Fit","Short",12)=="Short","panel: long labels are cut to the row");
        var wrap=(List<string>)M("Wrap","Slot 1: 14 pieces, ID 1A2B3C4D, saved 18 Dec 16:40 and some more words",30);
        Check(wrap.Count==3&&wrap.All(l=>l.Length<=30)&&string.Join(" ",wrap)=="Slot 1: 14 pieces, ID 1A2B3C4D, saved 18 Dec 16:40 and some more words","panel: the preview wraps at spaces");
        foreach(var w in Enum.GetNames(whoT)) for(int tab=0;tab<4;tab++) foreach(var r in Rows(tab,State(w,null))){
            if(Split(tab,r.l).Item1.Trim().Length==0){ Check(false,$"panel: tab {tab} as {w}: '{r.l}' has text"); return; } }
        Check(true,"panel: every row keeps some text after the split");
    }    // Synthetic pieces only (no saved slots): a companion face on an Online outfit.
    static void CompanionTests(Type jl,Type prof,Func<string,uint> J){
        const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        uint Head=0x378AD10C, Hair=0x864B03AE, Brows=0x0EAF8BBE, Eyes=0xDE72533B, Teeth=0x96EDAE5C, Up=J("bodies_upper"), Low=J("bodies_lower");
        uint Shirt=J("shirts_full"), Pants=J("pants"), Boots=J("boots"), Hat=J("hats");
        MetaTag T(uint d)=>new MetaTag{Drawable=d,Albedo=d^0x1111,Normal=d^0x2222,Material=d^0x3333,Palette=0,Tint0=1,Tint1=2,Tint2=3};
        Appearance A(uint model,params uint[] d)=>new Appearance{Model=model,Tags=d.Select(T).ToList()};
        uint mpm=(uint)prof.GetField("MpMale").GetValue(null), charles=(uint)prof.GetField("Charles").GetValue(null);
        Check(mpm==J("mp_male")&&(uint)prof.GetMethod("CompanionFor").Invoke(null,new object[]{mpm})==charles
              &&(uint)prof.GetMethod("CompanionFor").Invoke(null,new object[]{J("mp_female")})==J("cs_mrsadler"),"companion for Online bodies: man=Charles, woman=Sadie");
        // Charles (the companion model): head, hair, brows, eyes, teeth, body upper/lower and his own clothes
        var cs=A(charles,0xC1,0xC2,0xC3,0xC4,0xC5,0xC6,0xC7,0xC8,0xC9);
        var csCats=new[]{Head,Hair,Brows,Eyes,Teeth,Up,Low,Shirt,Pants};
        var faceT=(ITuple)jl.GetMethod("CompanionFace",S).Invoke(null,new object[]{cs,csCats,true});
        var face=(Appearance)faceT[0]; var fc=(uint[])faceT[1];
        Check(face.Tags.Count==7&&!face.Tags.Any(t=>t.Drawable==0xC8||t.Drawable==0xC9),"capture: 5 face pieces + 2 skin, no clothes");
        // Online outfit: its own head, hair, brows, eyes, teeth, body, and clothes
        var mp=A(mpm,0xA1,0xA2,0xA3,0xA4,0xA5,0xA6,0xA7,0xA8,0xA9,0xAA,0xAB);
        var mpCats=new[]{Head,Hair,Brows,Eyes,Teeth,Up,Low,Shirt,Pants,Boots,Hat};
        Func<Appearance,uint[],bool,Appearance> merge=(o,oc,body)=>(Appearance)jl.GetMethod("CompanionMerge",S).Invoke(null,new object[]{o,oc,face,fc,body});
        bool Has(Appearance a,uint d)=>a.Tags.Any(t=>t.Drawable==d);
        var m=merge(mp,mpCats,false);
        Check(Has(m,0xC1)&&Has(m,0xC2)&&!Has(m,0xA1)&&!Has(m,0xA2)&&Has(m,0xA6)&&Has(m,0xA7)&&Has(m,0xAB)&&m.Tags.Count==11,
              "merge: Charles's face on RDO clothes, Online skin kept");
        var mb=merge(mp,mpCats,true);
        Check(Has(mb,0xC6)&&Has(mb,0xC7)&&!Has(mb,0xA6)&&!Has(mb,0xA7)&&Has(mb,0xA8)&&mb.Tags.Count==11,"merge with skin: Charles's body skin, clothes kept");
        Check(mb.Model==mpm,"merge keeps the Online model");
        var on=(bool)jl.GetMethod("CompanionOn",S).Invoke(null,new object[]{m,CatsOf(m,face,fc,mp,mpCats),face,fc,false});
        Check(on,"merged look is recognised as the companion's");
        Check(!(bool)jl.GetMethod("CompanionOn",S).Invoke(null,new object[]{mp,mpCats,face,fc,false}),"plain Online look is not");
        // refusals
        void Refused(string what,Action act){ try{act();Check(false,what);}catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException,what);} }
        Refused("two heads in the outfit: refused",()=>merge(A(mpm,0xA1,0xA2,0xA3,0xA4,0xA5,0xA6,0xA7,0xAE),new[]{Head,Hair,Brows,Eyes,Teeth,Up,Low,Head},false));
        Refused("capture without a head: refused",()=>jl.GetMethod("CompanionFace",S).Invoke(null,new object[]{A(charles,0xC2,0xC3,0xC4,0xC5,0xC6),new[]{Hair,Brows,Eyes,Teeth,Up},true}));
        Refused("category list out of step: refused",()=>merge(mp,mpCats.Take(5).ToArray(),false));
        // an outfit with no head (hat-only Online preset): merge gives exactly the companion's head
        var nohead=merge(A(mpm,0xA2,0xA3,0xA6,0xA7,0xA8,0xAB),new[]{Hair,Brows,Up,Low,Shirt,Hat},false);
        Check(nohead.Tags.Count(t=>t.Drawable==0xC1)==1&&!Has(nohead,0xA2),"outfit without a head: companion head added once");
        // 1.5.14: Charles in clothes not his own (saddlebag): Arthur's head and body came with them.
        Func<Appearance,uint[],bool> headChanged=(o2,oc2)=>(bool)jl.GetMethod("HeadChanged",S).Invoke(null,new object[]{o2,oc2,face,fc});
        Check(!headChanged(cs,csCats),"Charles in his own outfit: head unchanged");
        var arthurOnCharles=A(charles,0xE1,0xE2,0xE6,0xE7,0xE8,0xE9,0xEA);   // Arthur's head, hair, body; Arthur's coat, pants, boots, hat
        var aoc=new[]{Head,Hair,Up,Low,Shirt,Pants,Boots};
        Check(headChanged(arthurOnCharles,aoc),"saddlebag outfit with Arthur's head: noticed");
        Func<string,bool,bool,bool,string> plan=(mode,hasFace,changed,online)=>(string)jl.GetMethod("ForeignPlan",S).Invoke(null,new object[]{mode,hasFace,changed,online});
        Check(plan("Online",true,true,true)=="online","mode Online: Online body with Charles's face");
        Check(plan("Online",true,true,false)=="body","Online clothes not loaded (restart needed): his own body instead");
        Check(plan("Body",true,true,true)=="body","mode Body: his own face and body back");
        Check(plan("Off",true,true,true)==null&&plan("Online",false,true,true)==null&&plan("Online",true,false,true)==null,"Off, no captured face, or nothing changed: JohnLook leaves it (Co-op's outfit fix)");
        var fixedBody=(Appearance)jl.GetMethod("CompanionMerge",S).Invoke(null,new object[]{arthurOnCharles,aoc,face,fc,true});
        Check(Has(fixedBody,0xC1)&&Has(fixedBody,0xC2)&&Has(fixedBody,0xC6)&&Has(fixedBody,0xC7)&&!Has(fixedBody,0xE1)&&!Has(fixedBody,0xE6)&&!Has(fixedBody,0xE7)
              &&Has(fixedBody,0xE8)&&Has(fixedBody,0xEA)&&fixedBody.Model==charles,"body fix: Charles's head, hair and body; Arthur's clothes kept, still the Charles model");
    }
    // Categories of a merged look, in its order (outfit pieces kept, then the face's).
    static uint[] CatsOf(Appearance merged,Appearance face,uint[] fc,Appearance outfit,uint[] oc){
        var c=new uint[merged.Tags.Count];
        for(int i=0;i<c.Length;i++){
            var d=merged.Tags[i].Drawable;
            int f=face.Tags.FindIndex(t=>t.Drawable==d);
            c[i]=f>=0?fc[f]:oc[outfit.Tags.FindIndex(t=>t.Drawable==d)];
        }
        return c;
    }
    // 1.6.4: Co-op's loader puts every RDR2Coop\*.dll into one context in name order and calls GetTypes() on each at once:
    // JohnLook.dll comes before RDR2Coop.dll. A JohnLook type whose layout needs a Co-op type (a field of the Appearance struct)
    // makes RDR2Coop resolve before the live copy is there, so a second copy with its own statics loads (20 XII: Swapped
    // false, Appear as empty, the menu opened in the copy and never drawn). Loading JohnLook's types must not touch RDR2Coop.
    sealed class LoaderProbe : System.Runtime.Loader.AssemblyLoadContext {
        public readonly List<string> Asked=new();
        public LoaderProbe():base("probe",isCollectible:true){}
        protected override Assembly Load(AssemblyName name){ Asked.Add(name.Name); return null; }
    }
    static void LoaderOrderTest(string dll){
        var probe=new LoaderProbe();
        using(var s=new MemoryStream(File.ReadAllBytes(dll))){
            var a=probe.LoadFromStream(s);
            var types=a.GetTypes();
            Check(!probe.Asked.Contains("RDR2Coop"),"loader order: JohnLook's types load without RDR2Coop (asked: "+string.Join(",",probe.Asked.Distinct())+")");
            var offenders=types.SelectMany(t=>t.GetFields(BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)
                    // value-type fields need their layout at type load (reference fields such as cached Predicate<MetaTag> don't;
                    // 1.5.16 had those and bound the live Co-op)
                    .Where(f=>f.FieldType.IsValueType&&(f.FieldType.Assembly.GetName().Name=="RDR2Coop"||f.FieldType.GenericTypeArguments.Any(g=>g.Assembly.GetName().Name=="RDR2Coop")))
                    .Select(f=>t.Name+"."+f.Name)).ToList();
            Check(offenders.Count==0,"no JohnLook field holds a Co-op type"+(offenders.Count>0?": "+string.Join(", ",offenders):""));
        }
        probe.Unload();
    }
    static int Main(string[] args){
        string dll=args[0], data=args[1];
        LoaderOrderTest(dll);
        var asm=Assembly.LoadFrom(dll);
        var jl=asm.GetType("Piec.JohnLook",true); var prof=asm.GetType("Piec.Profile",true);
        const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        var contractType=asm.GetType("Piec.CoopContract",true);
        var contract=Activator.CreateInstance(contractType,new object[]{typeof(RDR2Coop.Mod.CoopScript).Assembly});
        var missing=(List<string>)contractType.GetField("Missing").GetValue(contract);
        Check(missing.Count==0,"Co-op reflection contract"+(missing.Count==0?"":": "+string.Join(", ",missing)));
        var binding=contractType.GetMethod("Find").MakeGenericMethod(typeof(PropertyInfo))
            .Invoke(contract,new object[]{"SelfLook","ForeignTakenOver",false});
        Console.WriteLine("INFO Co-op foreign-clothes handoff "+(binding!=null?"available":"unavailable"));
        var coopPedRegistry=contractType.GetMethod("Find").MakeGenericMethod(typeof(FieldInfo))
            .Invoke(contract,new object[]{"Peds","Ours",false}) as FieldInfo;
        var coopPeds=coopPedRegistry?.GetValue(null) as HashSet<int>;
        Console.WriteLine("INFO Co-op Jack stand-in scaling "+(coopPeds!=null?"available":"unavailable"));
        uint olderJack=(uint)prof.GetField("OlderJack").GetValue(null);
        uint vanillaJack=(uint)prof.GetMethod("Joaat",S).Invoke(null,new object[]{"cs_jackmarston_teen"});
        bool ScaleJack(uint m,bool a,bool ready)=>(bool)jl.GetMethod("JackScaleCandidate",S).Invoke(null,new object[]{m,a,ready});
        Check((float)jl.GetField("OlderJackScale",S).GetRawConstantValue()==0.96f&&
            ScaleJack(olderJack,true,true)&&!ScaleJack(vanillaJack,true,true)&&
            !ScaleJack(olderJack,false,true)&&!ScaleJack(olderJack,true,false),
            "fixed 0.96 scale applies to a ready addon Jack only");
        int ParseJack(string value)=>(int)jl.GetMethod("ParseJackPreset",S).Invoke(null,new object[]{value});
        int PickJack(int wanted,int count,params int[] empty)=>(int)jl.GetMethod("PickJackPreset",S)
            .Invoke(null,new object[]{wanted,count,new HashSet<int>(empty)});
        Check(ParseJack("4")==3&&ParseJack("0")==12&&ParseJack("garbage")==12&&
            PickJack(3,5,0)==3&&PickJack(3,3,0)==1&&PickJack(0,2,0,1)==-1,
            "Jack remembers a valid native outfit and handles removed and empty presets");
        var incompatible=Activator.CreateInstance(contractType,new object[]{typeof(string).Assembly});
        var incompatibleMembers=(List<string>)contractType.GetField("Missing").GetValue(incompatible);
        Check(incompatibleMembers.Contains("SelfLook.Want")&&incompatibleMembers.Contains("SettingsTab.SaveAppear")&&
            incompatibleMembers.Contains("Looks.Apply"),"incompatible Co-op reports missing contract members together");
        Func<string,Appearance> read=p=>(Appearance)prof.GetMethod("Read",S).Invoke(null,new object[]{Path.Combine(data,p)});
        Func<Appearance,Appearance,Appearance> withFace=(o,f)=>(Appearance)jl.GetMethod("WithFace",S).Invoke(null,new object[]{o,f});
        Func<Appearance,Appearance,bool> same=(a,b)=>(bool)jl.GetMethod("SameAppearance",S).Invoke(null,new object[]{a,b});
        Action<Appearance> checkFace=f=>jl.GetMethod("CheckFace",S).Invoke(null,new object[]{f});
        bool Has(Appearance a,uint d)=>a.Tags.Any(t=>t.Drawable==d);
        Func<string,string,Appearance> read2=(d,n)=>(Appearance)prof.GetMethod("Read",S).Invoke(null,new object[]{Path.Combine(d,n)});

        var face=read("Motherhood.face");
        Check(face.Tags.Count==7,"Motherhood.face has 7 face tags");
        try{checkFace(face);Check(true,"CheckFace accepts Motherhood.face");}catch{Check(false,"CheckFace accepts Motherhood.face");}

        var s4=read("John-4.look"); var m4=withFace(s4,face);
        Check(Has(s4,0x92D15AB2)&&Has(s4,0xCF62E176),"slot 4 stored with other hair and NPC head");
        Check(Has(m4,0xDF04AF3E)&&Has(m4,0xC266C5FA),"slot 4 merged: template hair and player head");
        Check(!Has(m4,0x92D15AB2)&&!Has(m4,0x4E9442CE)&&!Has(m4,0xF2010761)&&!Has(m4,0xF6B5A71E)&&!Has(m4,0xCF62E176)&&!Has(m4,0x9219553B),"slot 4 merged: old hair, beards, NPC head parts removed");
        Check(m4.Tags.Count==s4.Tags.Count-9+7,"slot 4 merged: 12 clothing tags kept + 7 face");
        Check(s4.Tags.Where(t=>!m4.Tags.Any(u=>u.Drawable==t.Drawable)).Count()==9,"slot 4 merged: exactly the 9 face tags replaced");

        var s2=read("John-2.look"); var m2=withFace(s2,face);
        Check(!Has(m2,0xCF62E176)&&Has(m2,0xC266C5FA),"slot 2 merged: NPC head replaced");

        uint Category(string name)=>(uint)prof.GetMethod("Joaat",S).Invoke(null,new object[]{name});
        uint upper=Category("bodies_upper"),lower=Category("bodies_lower");
        var knownCategory=jl.GetMethod("Known",S);
        const uint wrongTorso=101,wrongLegs=102,johnTorso=201,johnLegs=202;
        var campLook=new Appearance{Model=face.Model,Tags=new List<MetaTag>(m4.Tags){
            new MetaTag{Drawable=wrongTorso},new MetaTag{Drawable=wrongLegs}}};
        var knownBody=new Appearance{Model=face.Model,Tags=new List<MetaTag>{
            new MetaTag{Drawable=johnTorso},new MetaTag{Drawable=johnLegs}}};
        var campCats=m4.Tags.Select(t=>(uint)knownCategory.Invoke(null,new object[]{t.Drawable})).Concat(new[]{upper,lower}).ToArray();
        var repaired=(Appearance)jl.GetMethod("JohnBody",S).Invoke(null,
            new object[]{campLook,campCats,face,knownBody,new[]{upper,lower},true});
        Check(Has(repaired,johnTorso)&&Has(repaired,johnLegs)&&!Has(repaired,wrongTorso)&&!Has(repaired,wrongLegs),
            "camp reset with John's face already on: replaces Arthur torso and legs");
        Check(m4.Tags.All(t=>Has(repaired,t.Drawable)),"full body repair keeps selected clothes, face, hair and beard");
        var rebuildJohn=jl.GetMethod("JohnWithActiveFace",S);
        var fromSaved=(Appearance)rebuildJohn.Invoke(null,new object[]{s4,null,face});
        Check(same(fromSaved,m4)&&Has(fromSaved,0xC266C5FA)&&!Has(fromSaved,0xCF62E176),
            "Sadie to John: a restored disk outfit gets active hair, beard and player head");
        const uint unknownHead=911;
        var rejoinLook=new Appearance{Model=face.Model,Tags=new List<MetaTag>(repaired.Tags){
            new MetaTag{Drawable=unknownHead}}};
        uint[] restoreCats=repaired.Tags.Select(t=>t.Drawable==johnTorso?upper:t.Drawable==johnLegs?lower:
            (uint)knownCategory.Invoke(null,new object[]{t.Drawable})).Concat(new[]{0x378AD10Cu}).ToArray();
        var fromLive=(Appearance)rebuildJohn.Invoke(null,new object[]{rejoinLook,restoreCats,face});
        Check(same(fromLive,repaired)&&!Has(fromLive,unknownHead)&&Has(fromLive,johnTorso)&&Has(fromLive,johnLegs),
            "Sadie to John: live categories remove an unmapped head and retain John's torso and legs");
        const uint arthur=0x0D7114C9;
        bool RetryModel(uint w,uint m,bool scene,int retries)=>(bool)jl.GetMethod("RetryWardrobeModel",S)
            .Invoke(null,new object[]{w,m,arthur,scene,retries});
        Check(RetryModel(m4.Model,arthur,false,0)&&RetryModel(Category("cs_charlessmith"),arthur,false,0),
            "wardrobe can request John or Charles again after the engine returned to Arthur");
        Check(!RetryModel(m4.Model,m4.Model,false,0)&&!RetryModel(0,arthur,false,0)&&
            !RetryModel(m4.Model,arthur,true,0)&&!RetryModel(m4.Model,arthur,false,2),
            "wardrobe does not repeat an accepted model, undo an explicit choice, interrupt a scene or retry indefinitely");
        uint shirt=Category("shirts_full"), boots=Category("boots");
        var entry=new Appearance{Model=arthur,Tags=new List<MetaTag>{new(){Drawable=301},new(){Drawable=320}}};
        var preview=new Appearance{Model=arthur,Tags=new List<MetaTag>{new(){Drawable=302,Albedo=2},new(){Drawable=320}}};
        var confirmed=new Appearance{Model=arthur,Tags=new List<MetaTag>{
            new(){Drawable=302,Albedo=2,Material=21,Tint0=9},new(){Drawable=320},new(){Drawable=777}}};
        bool ConfirmOutfit(Appearance a,Appearance b,Appearance c)=>(bool)jl.GetMethod("ConfirmWardrobeOutfit",S)
            .Invoke(null,new object[]{a,b,c,new[]{shirt,boots}});
        Check(ConfirmOutfit(entry,preview,confirmed)&&ConfirmOutfit(entry,preview,preview),
            "wardrobe keeps confirmed clothing when dirt, tint and incidental pieces change");
        Check(!ConfirmOutfit(entry,preview,entry)&&!ConfirmOutfit(entry,entry,confirmed),
            "wardrobe rejects a cancelled preview and a story change lacking the selected garments");
        bool DropRestore(bool identity,bool wardrobe)=>(bool)jl.GetMethod("DropPendingRestore",S)
            .Invoke(null,new object[]{identity,wardrobe});
        Check(!DropRestore(false,false)&&DropRestore(true,false)&&DropRestore(false,true),
            "mount and camp keep the pending look for the same ped and preset; a new identity or wardrobe invalidates it");
        bool NativeSelect(bool window,bool eligible,bool clothes,bool reference,bool sameClothes,bool hashChanged)=>
            (bool)jl.GetMethod("ConfirmNativeSelection",S).Invoke(null,new object[]{window,eligible,clothes,reference,sameClothes,hashChanged});
        Check(NativeSelect(true,true,true,false,false,true)&&!NativeSelect(true,true,true,false,false,false),
            "a changed native outfit hash confirms a selection after a missing or uncategorised saved outfit");
        Check(NativeSelect(true,true,true,true,false,false)&&!NativeSelect(true,true,true,true,true,true)&&
            !NativeSelect(true,false,true,true,false,true)&&!NativeSelect(false,true,true,true,false,true),
            "a confirmed clothing delta is limited to the native outfit window and the eligible current character");
        // 1.6.3 (20 XII solo test)
        var tabs163=jl.Assembly.GetType("Piec.MenuTabs",true);
        Check((string)tabs163.GetField("DefaultPad").GetValue(null)=="RBDown"&&
              tabs163.GetMethod("PadHint").Invoke(null,new object[]{"DpadDown"}) is string hint&&hint.Contains("RBDown")&&
              tabs163.GetMethod("PadHint").Invoke(null,new object[]{"RBDown"})==null,
              "new ini files get RB+D-pad down; an existing DpadDown only gets a hint");
        bool Stale(bool same,long ms)=>(bool)tabs163.GetMethod("StaleMenu").Invoke(null,new object[]{same,ms});
        Check(!Stale(true,14999)&&Stale(true,15000)&&!Stale(false,60000),
              "another Co-op list counts as stuck only when the same list is still open after 15 s");
        uint arthurHead=0x5053A360u, johnHead=0xC266C5FAu;
        bool Dressed(uint model,uint head,bool reset,uint wardrobe,bool clothes,bool same,bool mission)=>
            (bool)jl.GetMethod("DressedByGame",S).Invoke(null,new object[]{model,head,reset,wardrobe,clothes,same,mission});
        Check(Dressed(0x00B69710u,arthurHead,false,0u,true,false,false),"saddlebag: Arthur's head on John after a stable change is taken as a selection");
        Check(!Dressed(0x00B69710u,johnHead,false,0u,true,false,false)&&!Dressed(0x0D7114C9u,arthurHead,false,0u,true,false,false)&&
              !Dressed(0x00B69710u,arthurHead,true,0u,true,false,false)&&!Dressed(0x00B69710u,arthurHead,false,0x00B69710u,true,false,false)&&
              !Dressed(0x00B69710u,arthurHead,false,0u,true,true,false)&&!Dressed(0x00B69710u,arthurHead,false,0u,true,false,true),
              "not a selection: John's head, Arthur himself, right after a ped/camp change, the wardrobe, same clothes, a story mission");
        bool Again(uint wanted,uint cur,uint story,bool swapped,bool scene,bool wardrobeOpen,int tries)=>
            (bool)jl.GetMethod("NeedAppearAsAgain",S).Invoke(null,new object[]{wanted,cur,story,swapped,scene,wardrobeOpen,tries});
        Check(Again(0x00B69710u,0x0D7114C9u,0x0D7114C9u,false,false,false,0),"Appear as John lost to the story Arthur: ask Co-op again");
        Check(!Again(0u,0x0D7114C9u,0x0D7114C9u,false,false,false,0)&&!Again(0x00B69710u,0x00B69710u,0x0D7114C9u,false,false,false,0)&&
              !Again(0x00B69710u,0x0D7114C9u,0x0D7114C9u,false,true,false,0)&&!Again(0x00B69710u,0x0D7114C9u,0x0D7114C9u,false,false,true,0)&&
              !Again(0x00B69710u,0x0D7114C9u,0x0D7114C9u,false,false,false,3)&&!Again(0x12345678u,0x0D7114C9u,0x0D7114C9u,false,false,false,0),
              "no request: own character, already worn, a story scene, the wardrobe open, three tries used, an unknown model");
        string Change(int a,int b,uint m0,uint m,int p0,int p,bool c0,bool c,bool h0,bool h,bool w0,bool w)=>
            (string)jl.GetMethod("ChangeLine",S).Invoke(null,new object[]{a,b,m0,m,p0,p,c0,c,h0,h,w0,w});
        Check(Change(1,2,0x0D7114C9u,0x00B69710u,-1,0,false,false,false,true,false,false)=="Change: ped 1->2, model 0D7114C9->00B69710, preset 0->1, mounted",
              "change line names ped, model, preset and mount events");
        // 1.6.5: John's own body under every look (20 XII 01:40: saddlebag looks with no bodies_upper/lower, holes).
        const uint Up=0x0B3966C9u, Low=0x823687F5u, HeadCat=0x378AD10Cu, Cloth=0x2026C46Du;
        MetaTag T(uint d)=>new MetaTag{Drawable=d,Albedo=d^1,Normal=d^2,Material=d^3};
        Appearance Look(params uint[] d)=>new Appearance{Model=0x00B69710u,Tags=d.Select(T).ToList()};
        var bodyLook=Look(0xC266C5FAu,0x11u,0x12u,0x13u,0xB1u,0xB2u);
        var bodyCats=new uint[]{HeadCat,Cloth,Cloth,Cloth,Up,Low};
        Appearance WithBody(Appearance target,Dictionary<uint,uint> catOf,out int replaced){
            var args=new object[]{target,catOf,bodyLook,bodyCats,0};
            var r=(Appearance)jl.GetMethod("WithJohnBody",S).Invoke(null,args); replaced=(int)args[4]; return r;
        }
        var cat=new Dictionary<uint,uint>{{0xC266C5FAu,HeadCat},{0xA1u,Up},{0xA2u,Low},{0xB1u,Up},{0xB2u,Low}};
        var noBody=Look(0xC266C5FAu,0x21u,0x22u,0x23u,0x24u,0x25u);
        var fixedNoBody=WithBody(noBody,cat,out int r0);
        Check(r0==0&&fixedNoBody.Tags.Count==8&&fixedNoBody.Tags.Any(t=>t.Drawable==0xB1u)&&fixedNoBody.Tags.Any(t=>t.Drawable==0xB2u),
              "a saddlebag look without a body gets John's upper and lower body");
        var arthurBody=Look(0xC266C5FAu,0x21u,0x22u,0x23u,0x24u,0xA1u,0xA2u);
        var fixedArthur=WithBody(arthurBody,cat,out int r1);
        Check(r1==2&&fixedArthur.Tags.Count==7&&!fixedArthur.Tags.Any(t=>t.Drawable==0xA1u||t.Drawable==0xA2u)&&fixedArthur.Tags.Count(t=>t.Drawable==0xB1u||t.Drawable==0xB2u)==2,
              "another body (Arthur's) is replaced by John's, never doubled");
        var again=WithBody(fixedArthur,cat,out int r2);
        Check(r2==2&&again.Tags.Count==7,"putting John's body on twice changes nothing");
        bool Source(uint model,uint head,uint[] cs)=>(bool)jl.GetMethod("BodySource",S).Invoke(null,new object[]{model,head,cs});
        Check(Source(0x00B69710u,0xC266C5FAu,bodyCats)&&!Source(0x00B69710u,0x5053A360u,bodyCats)&&
              !Source(0x00B69710u,0xC266C5FAu,new uint[]{HeadCat,Cloth,Up})&&!Source(0x0D7114C9u,0xC266C5FAu,bodyCats)&&
              !Source(0x00B69710u,0xC266C5FAu,new uint[]{HeadCat,Up,Up,Low}),
              "John's body is learned only from PLAYER_THREE with John's head and exactly one upper and one lower body");
        // 1.6.10 (test run 2): a companion's stats never replace the snapshot; garments of category 0 count as clothes.
        {
            bool VS(int h,int m,int[] c,float d)=>(bool)jl.GetMethod("ValidStats",S).Invoke(null,new object[]{h,m,c,d});
            Check(VS(150,150,new[]{100,75,75},42f)&&!VS(150,1200,new[]{int.MinValue,0,0},0f)&&!VS(0,150,new[]{100,75,75},42f)&&
                  !VS(200,150,new[]{100,75,75},42f)&&!VS(150,150,new[]{100,75,75},float.NaN)&&!VS(150,150,new[]{101,75,75},1f),
                  "stats snapshot: Sadie's reading (cores -2147483648, 14:52:06) and other bad values are refused");
            int CP(uint[] c)=>(int)jl.GetMethod("ClothingPieces",S).Invoke(null,new object[]{c});
            Check(CP(new uint[]{0x378AD10Cu,0x864B03AEu,0,0,0,0x0B3966C9u})==3&&CP(new uint[]{0x378AD10Cu,0x864B03AEu})==0,
                  "clothing count: unknown (category 0) pieces are garments (Jack presets 11 and 14 read '0 clothing')");
        }
        // 1.6.9: categories by asset name (Charles's pieces seen 20 XII), Jack's head independent of the outfit.
        {
            uint jn(string n)=>(uint)prof.GetMethod("Joaat",S).Invoke(null,new object[]{n});
            uint NC(MetaTag t)=>(uint)jl.GetMethod("NamedCat",S).Invoke(null,new object[]{t});
            MetaTag D(string n)=>new MetaTag{Drawable=jn(n),Albedo=1,Normal=2,Material=3};
            Check(NC(D("cs_charlessmith_ms1_head_000"))==0x378AD10Cu&&NC(D("cs_charlessmith_ms1_hair_000"))==0x864B03AEu&&
                  NC(D("cs_charlessmith_ms1_eye_cap_000"))==0xF87BA513u&&NC(D("cs_charlessmith_ms1_nude_upper_002"))==0x0B3966C9u&&
                  NC(D("cs_charlessmith_ms1_shirt_000"))==0&&NC(D("cs_mrsadler_ms1_head_001"))==0x378AD10Cu&&NC(D("hair_mr1_017"))==0x864B03AEu,
                  "categories by asset name: Charles's head, hair, eye cap and body; his shirt stays clothes; Sadie's head; RDO hair");
            var adult=new Appearance{Model=0x12527F92u,Tags=new List<MetaTag>{D("cs_abemaclean_ms1_head_000"),D("cs_johnmarston_ms1_hair_000"),D("hair_mr1_017"),
                D("mp_stache_mr1_lbt_009"),D("player_three_ms1_nude_upper_000_glove"),D("player_three_ms1_gloves_000_full"),D("player_zero_hat_004")}};
            Appearance Head(Appearance a,int h,int b)=>(Appearance)jl.GetMethod("JackHeadLook",S).Invoke(null,new object[]{a,h,b});
            var young=Head(adult,0,0);
            Check(young.Tags.Count(t=>t.Drawable==jn("cs_mp_seth_ms1_head_000"))==1&&young.Tags.Count(t=>NC(t)==0x378AD10Cu)==1&&
                  young.Tags.Any(t=>t.Drawable==jn("cs_abemaclean_ms1_hair_000"))&&!young.Tags.Any(t=>t.Drawable==jn("hair_mr1_017"))&&
                  !young.Tags.Any(t=>t.Drawable==jn("mp_stache_mr1_lbt_009"))&&young.Tags.Any(t=>t.Drawable==jn("player_zero_hat_004"))&&
                  young.Tags.Any(t=>t.Drawable==jn("player_zero_nude_upper_000_glove"))&&!young.Tags.Any(t=>t.Drawable==jn("player_three_ms1_nude_upper_000_glove")),
                  "Jack: an outfit preset brings clothes and hat only; the young head, short hair, no moustache; the gloved body with forearms");
            var longHair=Head(adult,1,1);
            Check(longHair.Tags.Count(t=>NC(t)==0x864B03AEu)==2&&longHair.Tags.Count(t=>t.Drawable==jn("mp_stache_mr1_lbt_009"))==1&&
                  Head(young,0,0).Tags.Count==young.Tags.Count,"Jack: long hair (adult pair) and moustache on request; putting the head on twice changes nothing");
        }
        // 1.6.5 (test 20 XII 01:40-02:00): Jack's moustache, saddlebag looks never kept, weapons, Charles's scale, the pad.
        uint stache=(uint)jl.GetField("JackStache",S).GetValue(null);
        Appearance JackLook(params uint[] d)=>new Appearance{Model=0x12527F92u,Tags=d.Select(T).ToList()};
        Appearance Beard(Appearance a,int b)=>(Appearance)jl.GetMethod("JackBeardLook",S).Invoke(null,new object[]{a,b});
        var withStache=JackLook(0x31u,0x32u,0x33u,stache,0x34u,0x35u);
        var shaved=Beard(withStache,0);
        Check(shaved.Tags.Count==5&&!shaved.Tags.Any(t=>t.Drawable==stache),"Jack clean shaven: the moustache piece is taken off");
        var dark=Beard(shaved,1); var light=Beard(withStache,2);
        uint ja(string n)=>(uint)prof.GetMethod("Joaat",S).Invoke(null,new object[]{n});
        Check(dark.Tags.Count(t=>t.Drawable==stache)==1&&dark.Tags.Single(t=>t.Drawable==stache).Albedo==ja("player_three_ms1_beard_000_c0_000_ab")&&
              light.Tags.Count==6&&light.Tags.Single(t=>t.Drawable==stache).Albedo==ja("beard_mr1_000_c0_005_ab")&&
              light.Tags.Single(t=>t.Drawable==stache).Palette==ja("metaped_tint_hair")&&stache==ja("mp_stache_mr1_lbt_009"),
              "Jack moustaches: exactly one, the two albedos of player_jack.ymt, hair palette");
        bool Allowed(uint m,Appearance a)=>(bool)jl.GetMethod("LastLookAllowed",S).Invoke(null,new object[]{m,a});
        var saddlebag=JackLook(0x5053A360u,0x41u,0x42u,0x43u,0x44u);
        Check(!Allowed(0x12527F92u,saddlebag)&&!Allowed(0x53DD98DFu,saddlebag)&&Allowed(0x0D7114C9u,saddlebag)&&Allowed(0x12527F92u,withStache),
              "a look with Arthur's head is never a last outfit for anyone but Arthur (20 XII Last-12527F92 and Last-53DD98DF)");
        bool Story(uint m)=>(bool)jl.GetMethod("TakesStoryClothes",S).Invoke(null,new object[]{m});
        Check(Story(0x0D7114C9u)&&Story(0x00B69710u)&&Story(ja("mp_male"))&&!Story(0x12527F92u)&&!Story(0x53DD98DFu)&&!Story(ja("cs_dutch")),
              "saddlebag clothes: only Arthur, John and the Online bodies take them");
        int Clamp(int before,int have)=>(int)jl.GetMethod("ClampThrown",S).Invoke(null,new object[]{before,have});
        Check(Clamp(0,8)==0&&Clamp(3,8)==3&&Clamp(5,2)==2&&Clamp(4,4)==4,"weapons after a model change: no new dynamite (0 -> 8 stays 0), fewer stays fewer");
        float Scale(float c,float o)=>(float)jl.GetMethod("CompanionScale",S).Invoke(null,new object[]{c,o});
        Check(Math.Abs(Scale(1.80f,1.70f)-1.80f/1.70f)<1e-4&&Scale(0,1.7f)==1f&&Scale(3f,1.5f)==1.15f&&Scale(1.2f,1.7f)==0.9f,
              "Charles on the Online body: his height over the body's, limited to 0.9-1.15, 1 when unknown");
        bool Held(int b,int m)=>(bool)jl.GetMethod("PadComboHeld",S).Invoke(null,new object[]{(ushort)b,(ushort)m});
        Check(Held(0x0202,0x0202)&&Held(0x1203,0x0202)&&!Held(0x0200,0x0202)&&!Held(0x0002,0x0202)&&Held(0x0002,0x0002)&&!Held(0xFFFF,0),
              "XInput pad: RB+D-pad down needs both, D-pad down alone, off never");
        // 1.6.6 (20 XII 02:10): John's body by skin and mesh, never by the native's random categories; John's skin on the look's
        // own body meshes, a missing body always added; health put back after a model change.
        MetaTag Tx(uint d,uint a,uint n,uint m)=>new MetaTag{Drawable=d,Albedo=a,Normal=n,Material=m};
        uint BodyCatOf(MetaTag t)=>(uint)jl.GetMethod("BodyCat",S).Invoke(null,new object[]{t});
        var arthurUp=Tx(0xAF8D1F43u,0x4376B868u,0x07F772D2u,0x746C2134u); var arthurLow=Tx(0x36B423EDu,0xDC8C527Au,0x1DA1657Fu,0x53C49D87u);
        var johnUp=Tx(0x74D9389Eu,0x79F4BBEEu,0x1759A86Du,0x1F8E36F2u); var coat=Tx(0x44197C77u,0x5E009914u,0x28F2648Cu,0xE3D10DABu);
        Check(BodyCatOf(arthurUp)==Up&&BodyCatOf(johnUp)==Up&&BodyCatOf(arthurLow)==Low&&BodyCatOf(coat)==0,
              "body pieces told by skin and mesh (02:12 logs): Arthur's and John's upper, the player lower; a garment is no body");
        Appearance Skin(Appearance a,out string what){ var args=new object[]{a,null,null,null}; var r=(Appearance)jl.GetMethod("JohnSkin",S).Invoke(null,args); what=(string)args[3]; return r; }
        var saddle=new Appearance{Model=0x00B69710u,Tags=new List<MetaTag>{T(0xC266C5FAu),coat,arthurUp,arthurLow,T(0x51u),T(0x52u)}};
        var skinned=Skin(saddle,out string w1);
        var sUp=skinned.Tags.Single(t=>t.Drawable==0xAF8D1F43u);
        Check(skinned.Tags.Count==6&&sUp.Albedo==0x79F4BBEEu&&sUp.Normal==0x1759A86Du&&skinned.Tags.Any(t=>t.Drawable==0x36B423EDu)&&skinned.Tags.Any(t=>t.Drawable==0x44197C77u)&&w1!=null,
              "saddlebag look on John: the coat's own body mesh stays and gets John's skin; garments and the lower body stay");
        var bare=new Appearance{Model=0x00B69710u,Tags=new List<MetaTag>{T(0xC266C5FAu),coat,T(0x51u),T(0x52u),T(0x53u)}};
        var filled=Skin(bare,out string w2);
        Check(filled.Tags.Count==7&&filled.Tags.Count(t=>BodyCatOf(t)==Up)==1&&filled.Tags.Count(t=>BodyCatOf(t)==Low)==1&&w2.Contains("added"),
              "a saved look without a body (Last-00B69710, 19 pieces) always gets an upper and a lower body");
        var again2=Skin(filled,out string w3);
        Check(again2.Tags.Count==7&&w3==null,"John's skin twice changes nothing");
        var jcats=(uint[])jl.GetMethod("JohnCats",S).Invoke(null,new object[]{saddle});
        Check(jcats[1]==0&&jcats[2]==Up&&jcats[3]==Low&&jcats[4]==0,"John's categories: an unknown garment is never a face part (02:12: the coat was taken as a head)");
        bool BadMigration(Appearance a,Appearance previous)=>(bool)jl.GetMethod("IsBadJohnMigration",S).Invoke(null,new object[]{a,previous});
        var oldJohn=new Appearance{Model=skinned.Model,Tags=skinned.Tags.Where(t=>BodyCatOf(t)!=Low).ToList()};
        var newJohn=new Appearance{Model=skinned.Model,Tags=skinned.Tags.Concat(new[]{T(0xB1C7BF91u)}).ToList()};
        Check(BadMigration(skinned,oldJohn)&&!BadMigration(newJohn,oldJohn),
              "skip the incomplete migration but accept a later saddlebag outfit using the same body meshes");
        float Gold(float seconds,long elapsed)=>(float)jl.GetMethod("RemainingGold",S).Invoke(null,new object[]{seconds,elapsed});
        float Delta(float old,float cur,float max)=>(float)jl.GetMethod("BarDelta",S).Invoke(null,new object[]{old,cur,max});
        Check(Gold(45,1500)==43.5f&&Gold(1,1500)==0&&Gold(float.NaN,0)==0,"gold time follows the player without renewing an expired bonus");
        Check(Delta(30,60,100)==-30&&Delta(98,20,90)==70&&Delta(-1,40,90)==0&&Delta(20,20,90)==0,"stamina restores by the signed difference with a cap");
        const string known="Last-00B69710-0.look";
        if(File.Exists(Path.Combine(data,known+".before-166"))&&File.Exists(Path.Combine(data,known))){
            var actual=read2(data,known);
            if(actual.Tags.Count==25)Check(!BadMigration(actual,read2(data,known+".before-166")),"Valentine: accept the actual 25-piece saddlebag profile after restart");
        }
        int Health(int s,int max,int now)=>(int)jl.GetMethod("RestoredHealth",S).Invoke(null,new object[]{s,max,now});
        Check(Health(150,200,100)==150&&Health(300,200,100)==200&&Health(-1,200,100)==100&&Health(150,0,100)==150,
              "health after a model change: the old value, never above the new ped's maximum");
        // Jack (~14), PM 20 XII: player_jack, scale 0.96 for that model only, native outfit variants, never John's head.
        uint jack=(uint)jl.Assembly.GetType("Piec.Profile").GetField("OlderJack").GetValue(null);
        bool JohnWalk(uint model)=>(bool)jl.GetMethod("UsesJohnWalk",S).Invoke(null,new object[]{model});
        Check(JohnWalk(0x00B69710u)&&JohnWalk(jack)&&!JohnWalk(0x0D7114C9u)&&!JohnWalk(0x155E51DBu),
              "John and older Jack get John's walk and other playables keep their own");
        bool JackScale(uint m)=>(bool)jl.GetMethod("JackScaleCandidate",S).Invoke(null,new object[]{m,true,true});
        Check(jack==(uint)jl.Assembly.GetType("Piec.Profile").GetMethod("Joaat").Invoke(null,new object[]{"player_jack"})&&
              (float)jl.GetField("OlderJackScale",S).GetValue(null)==0.96f&&JackScale(jack)&&!JackScale(0x00B69710u),
              "Jack (~14) is player_jack, scaled 0.96; John's scale is not touched");
        Check((bool)tabs163.GetMethod("StoryPresetCharacter").Invoke(null,new object[]{Enum.Parse(jl.Assembly.GetType("Piec.Who"),"OlderJack")})&&
              !Dressed(jack,arthurHead,false,0u,true,false,false),
              "Jack (~14) dresses from his ped's outfit variants; no John face logic on him");
        string RecoverSadie(bool ready,bool dressed,bool hidden,bool saved,int preset,int presets,int tries)=>
            jl.GetMethod("SadieRecovery",S).Invoke(null,new object[]{ready,dressed,hidden,saved,preset,presets,tries}).ToString();
        Check(RecoverSadie(false,false,true,true,4,8,0)=="SavedOutfit"&&
            RecoverSadie(false,false,true,false,4,8,0)=="NativeOutfit"&&
            RecoverSadie(true,false,true,true,4,8,1)=="NativeOutfit",
            "invisible Sadie after wardrobe: tries saved clothes, then the selected native preset");
        Check(RecoverSadie(true,false,true,true,4,8,2)=="DefaultOutfit"&&
            RecoverSadie(true,false,true,true,4,8,3)=="None"&&
            RecoverSadie(true,false,true,true,0,8,2)=="NativeOutfit",
            "Sadie's default fallback is bounded and used only when it differs from the selected preset");
        Check(RecoverSadie(true,true,true,true,4,8,2)=="Visibility"&&
            RecoverSadie(true,true,false,true,4,8,2)=="None",
            "Sadie is made visible only after a complete outfit is ready");
        bool Whistle(uint model,bool swapped,int ped,int last)=>(bool)jl.GetMethod("NeedsCharlesWhistle",S)
            .Invoke(null,new object[]{model,swapped,ped,last});
        uint charles=Category("cs_charlessmith");
        Check(Whistle(charles,true,102,101)&&!Whistle(charles,true,102,102)&&
            !Whistle(charles,false,102,0)&&!Whistle(Category("cs_mrsadler"),true,102,0)&&
            !Whistle(Category("mp_male"),true,102,0),
            "the player whistle is configured once per Charles ped; Sadie and Online retain their own setup");

        foreach(var n in new[]{"John.look","John-3.look","John-5.look"}){
            var s=read(n); Check(same(withFace(s,face),s),n+" already consistent: merge is a no-op");
        }
        try{checkFace(s4);Check(false,"CheckFace rejects a full outfit");}
        catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException,"CheckFace rejects a full outfit");}

        var dir=Path.Combine(Path.GetTempPath(),"jl-dry-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            Action<string,Appearance> save=(n,a)=>prof.GetMethod("Save",S).Invoke(null,new object[]{Path.Combine(dir,n),a});
            save(Path.Combine("new","profile.look"),repaired);
            Check(same(read2(dir,Path.Combine("new","profile.look")),repaired),"first save can create its data directory");
            var lastLookPath=jl.GetMethod("LastLookPath",S);
            string LastPath(uint model,int preset)=>(string)lastLookPath.Invoke(null,new object[]{dir,model,preset});
            string last=LastPath(m4.Model,0);
            save(Path.GetFileName(last),repaired);
            Check(same(read2(dir,Path.GetFileName(last)),repaired),"last outfit round trip includes the repaired body");
            Check(last!=LastPath(m4.Model,1)&&last!=LastPath(Category("cs_charlessmith"),0),
                "last outfit is isolated by model and preset, including preset 1");
            save(Path.GetFileName(last),m4);
            save(Path.GetFileName(last),s4);
            Check(same(read2(dir,Path.GetFileName(last)),s4)&&same(read2(dir,Path.GetFileName(last)+".bak"),m4)&&
                Directory.GetFiles(dir,"*.bak").Length==1,"repeated saves rotate one backup containing the previous outfit");
            foreach(int n in Enumerable.Range(1,4)){
                string legacy=last+"."+n.ToString("x32")+".bak";
                File.WriteAllText(legacy,n.ToString());
                File.SetLastWriteTimeUtc(legacy,new DateTime(2026,1,n,0,0,0,DateTimeKind.Utc));
            }
            File.WriteAllText(Path.Combine(dir,"keep.user.bak"),"user backup");
            prof.GetMethod("TrimLegacyBackups",S).Invoke(null,new object[]{dir});
            Check(Directory.GetFiles(dir,Path.GetFileName(last)+".*.bak").Length==2&&
                File.Exists(last+"."+4.ToString("x32")+".bak")&&File.Exists(last+"."+3.ToString("x32")+".bak")&&
                File.Exists(Path.Combine(dir,"keep.user.bak")),"legacy retention keeps the two newest and preserves an unrelated backup");
            save("Motherhood.face",face);
            Check(same(read2(dir,"Motherhood.face"),face),"style file save/read round trip");

            // A style that differs from Motherhood only in hair: take slot 4's hair tag in place of the template's.
            var style=new Appearance{Model=face.Model,Tags=face.Tags.Select(t=>t.Drawable==0xDF04AF3E?s4.Tags.First(u=>u.Drawable==0x92D15AB2):t).ToList()};
            save("Style.face",style);
            var tryStored=jl.GetMethods(S).First(m=>m.Name=="TryStoredFace"&&m.GetParameters().Length==3);
            int skipped=0;
            Action<string> countSkip=_=>skipped++;
            Func<string[],Appearance?> stored=names=>{var args2=new object[]{names.Select(n=>Path.Combine(dir,n)).ToArray(),countSkip,null};
                return (bool)tryStored.Invoke(null,args2)?(Appearance?)args2[2]:null;};
            var order=new[]{"Style.face","Motherhood.face","NativeJohn.face"};
            var got=stored(order);
            Check(got.HasValue&&Has(got.Value,0x92D15AB2)&&!Has(got.Value,0xDF04AF3E),"priority: active Style.face wins over Motherhood.face");

            var bytes=File.ReadAllBytes(Path.Combine(dir,"Style.face")); bytes[bytes.Length-1]^=0xFF;
            File.WriteAllBytes(Path.Combine(dir,"Style.face"),bytes);
            got=stored(order);
            Check(got.HasValue&&same(got.Value,face),"damaged Style.face (checksum) falls back to Motherhood.face");

            save("Style.face",s4);   // a full outfit saved as a style fails CheckFace
            got=stored(order);
            Check(got.HasValue&&same(got.Value,face),"Style.face that is not a face falls back to Motherhood.face");
            Check(skipped==2,"each skipped template is reported");

            File.Delete(Path.Combine(dir,"Style.face")); File.Delete(Path.Combine(dir,"Motherhood.face"));
            Check(!stored(order).HasValue,"no template files: nothing stored");
        } finally { Directory.Delete(dir,true); }

        // An outfit whose head is not in the table (unmapped NPC head) must not get a second head.
        var unmapped=new Appearance{Model=s4.Model,Tags=s4.Tags.Select(t=>t.Drawable==0xCF62E176?new MetaTag{Drawable=0x12345678,Albedo=t.Albedo,Normal=t.Normal,Material=t.Material,Palette=t.Palette}:t).ToList()};
        try{withFace(unmapped,face);Check(false,"unmapped head: merge refused");}
        catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException,"unmapped head: merge refused");}

        // Two known heads in one outfit are refused as well.
        var twoHeads=new Appearance{Model=s4.Model,Tags=s4.Tags.Concat(new[]{face.Tags.First(t=>t.Drawable==0xC266C5FA)}).ToList()};
        try{withFace(twoHeads,face);Check(false,"two heads: merge refused");}
        catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException,"two heads: merge refused");}

        // 1.5.9 menu keys: ParseKey(value,fallback,name). Only valid inputs here (invalid ones log to the real JohnLook.log).
        var parseKey=jl.GetMethod("ParseKey",S);
        string Key(string v,string fb)=>parseKey.Invoke(null,new object[]{v,Enum.Parse(parseKey.GetParameters()[1].ParameterType,fb),"Test"}).ToString();
        Check(Key("ScrollLock","F8")=="Scroll","menu key: ScrollLock alias");
        Check(Key("f8","Scroll")=="F8","menu key: F8, case ignored");
        Check(Key("Insert","F8")=="Insert","menu key: named key");
        Check(Key("None","F8")=="None"&&Key("off","F8")=="None","menu key: None/Off turns the second key off");
        // 1.5.11 companions: model hashes by name (joaat), and only John, Charles and Sadie pass the profile check.
        var prof2=jl.Assembly.GetType("Piec.Profile");
        uint J(string n)=>(uint)prof2.GetMethod("Joaat").Invoke(null,new object[]{n});
        Check(J("player_three")==0x00B69710u&&J("PLAYER_ZERO")==0x0D7114C9u,"joaat: John and Arthur model hashes");
        Check((string)prof2.GetMethod("CompanionName").Invoke(null,new object[]{J("CS_charlessmith")})=="Charles"
              &&(string)prof2.GetMethod("CompanionName").Invoke(null,new object[]{J("cs_mrsadler")})=="Sadie"
              &&prof2.GetMethod("CompanionName").Invoke(null,new object[]{0x0D7114C9u})==null,"companions: Charles and Sadie only");
        CompanionTests(jl,prof2,J);
        TabTests(jl.Assembly);        Console.WriteLine(fails==0?"ALL PASS":$"{fails} FAILED");
        return fails;
    }
}
