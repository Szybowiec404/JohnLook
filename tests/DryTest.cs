// Dry test for JohnLook pure logic against local .look/.face files. No game required.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using RDR2Coop.Net;

static class DryTest {
    static int fails;
    static void Check(bool ok,string name){ Console.WriteLine((ok?"PASS ":"FAIL ")+name); if(!ok)fails++; }
    static int Main(string[] args){
        string dll=args[0], data=args[1];
        var asm=Assembly.LoadFrom(dll);
        var jl=asm.GetType("Piec.JohnLook",true); var prof=asm.GetType("Piec.Profile",true);
        const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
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

        foreach(var n in new[]{"John.look","John-3.look","John-5.look"}){
            var s=read(n); Check(same(withFace(s,face),s),n+" already consistent: merge is a no-op");
        }
        try{checkFace(s4);Check(false,"CheckFace rejects a full outfit");}
        catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException,"CheckFace rejects a full outfit");}

        var dir=Path.Combine(Path.GetTempPath(),"jl-dry-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            Action<string,Appearance> save=(n,a)=>prof.GetMethod("Save",S).Invoke(null,new object[]{Path.Combine(dir,n),a});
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
              &&prof2.GetMethod("CompanionName").Invoke(null,new object[]{0x0D7114C9u})==null,"companions: Charles and Sadie only");        Console.WriteLine(fails==0?"ALL PASS":$"{fails} FAILED");
        return fails;
    }
}
