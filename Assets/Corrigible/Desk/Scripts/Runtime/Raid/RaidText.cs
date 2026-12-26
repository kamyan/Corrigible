using System.Collections.Generic;
using Corrigible.Core;
namespace Corrigible.Desk
{
    public static class RaidText
    {
        static readonly Dictionary<string,string> Sources=new Dictionary<string,string>
        {
            ["legend.move"]=Loc.N("Hareket"),
            ["legend.target"]=Loc.N("Yetenek hedefi"),
            ["legend.hit"]=Loc.N("Robot bu kareyi vuracak"),
            ["legend.channel"]=Loc.N("Elektrikli kanal"),
            ["legend.wake"]=Loc.N("Robot uyanacak"),
            // Savunmada uyanan robot yok: gelecek turun makinesinin karesi
            ["legend.arrival"]=Loc.N("Robot gelecek"),
            ["legend.order"]=Loc.N("Sıra: SIRA düğmesi"),
            ["legend.armor"]=Loc.N("Zırh: ilk hasarı karşılar"),
            ["legend.attack"]=Loc.N("Saldırı"),
            ["legend.repair"]=Loc.N("Onarım"),
            ["legend.shield"]=Loc.N("Kalkan"),
            ["legend.copy"]=Loc.N("Çoğaltma"),
            ["raid.unit.T"]=Loc.N("TEKNİSYEN"),
            ["raid.unit.E"]=Loc.N("EMP UZMANI"),
            ["raid.unit.A"]=Loc.N("ANALİST"),
            ["raid.event.fireNorth"]=Loc.N("{robot} kuzeye ateş ediyor"),
            ["raid.retreat.body"]=Loc.N("Ekip binadan çıkar; operasyon başarısız sayılır. Hedef dolaplar ayakta kalır."),
            ["raid.retreat.bodyLoot"]=Loc.N("Ekip binadan çıkar; operasyon başarısız sayılır. İkmal kasası geride kalır."),
            // Tesis baskını (aşama 7): düşen tahtada kalır; geri çekilmede yerde yatanlar ölür
            ["raid.retreat.bodyFacility"]=Loc.N("Ekip binadan çıkar; operasyon başarısız sayılır. Yerde yatanlar ölür."),
            ["raid.result.targetBroken"]=Loc.N("HEDEF KIRILDI"),
            ["rules.1"]=Loc.N("Kırmızı ok, gözcünün telsizden bildirdiği robot hamlesi; sırasını SIRA düğmesi gösterir."),
            ["rules.2"]=Loc.N("Seç, taşı, kullan: taşa tıkla, mavi kareye taşı, kartta yeteneğin kutusuna, sonra hedefe tıkla. EMRİ İLET emri telsizle iletir."),
            ["rules.3"]=Loc.N("Zırh: hedef dolaplara EMP ve dinamit işlemez; sabotaj, itilen robot, patlama ve makine saldırısı işler."),
            ["rules.4"]=Loc.N("İtme: çarpan da çarpılan da 1 hasar alır; duvara çarpan robot düz duvarı çatlatır, ikincisi yıkar; kanala düşen de 1 hasar alır."),
            ["rules.5"]=Loc.N("Üç telsiz istasyonunu koru: üçü de yıkılırsa baskın kaybedilir. Makineler ekibe ve istasyonlara nişan alır; hedef kaçarsa önündekine vurur, duvara da. Yıkılan her istasyon GÜVEN'i düşürür; kazanınca ayakta kalan her 2 istasyon +1 GÜVEN."),
            // Savunma kazanılınca ayakta kalan istasyon güven kazandırmaz
            ["rules.5.defense"]=Loc.N("Üç telsiz istasyonunu koru: üçü de yıkılırsa kanat düşer. Makineler ekibe ve istasyonlara nişan alır; hedef kaçarsa önündekine vurur, duvara da. Yıkılan her istasyon GÜVEN'i düşürür."),
            ["rules.6"]=Loc.N("Kazan: bütün hedef dolapları kır, sonra bütün ekip giriş karelerinden çıksın. Tur sınırı yok; bütün uzmanlar düşerse baskın kaybedilir. Kaçışta geri çekilme yok. Alınan hasar sığınağa yara olarak döner; zırh plakası ilk darbeyi karşılar."),
        };
        public static string Get(string key)=>key!=null&&Sources.TryGetValue(key,out var value)?Loc.T(value):key;
    }
}
