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

        var tmp=Path.Combine(Path.GetTempPath(),"jl-dry-"+Guid.NewGuid().ToString("N")+".face");
        prof.GetMethod("Save",S).Invoke(null,new object[]{tmp,face});
        Check(same((Appearance)prof.GetMethod("Read",S).Invoke(null,new object[]{tmp}),face),"style file save/read round trip");
        File.Delete(tmp);
        Console.WriteLine(fails==0?"ALL PASS":$"{fails} FAILED");
        return fails;
    }
}
