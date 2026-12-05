using DocReviewer.Api.Models;

namespace DocReviewer.Api.Services;

public static class Nis2Catalog
{
    public static List<Nis2Requirement> GetDefaultRequirements()
    {
        return new List<Nis2Requirement>
        {
            new Nis2Requirement
            {
                Code = "NIS2-AC-01",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés i) pont",
                Category = "Hozzáférés-vezérlés",
                Title = "Felhasználói hozzáférések életciklus-kezelése",
                Description = "A szervezet a felhasználói fiókok létrehozását, módosítását, felülvizsgálatát és megszüntetését dokumentált eljárás szerint végzi.",
                ExpectedControl = "Jóváhagyáshoz kötött hozzáférés-kiadás, szerepköralapú jogosultságok, valamint a munkaviszony vagy feladatkör változásakor végrehajtott módosítás és visszavonás.",
                RequiredEvidence = "Hozzáférés-kezelési szabályzat, jóváhagyott hozzáférési kérelmek, fiók-életciklus naplók és a kilépők hozzáférés-visszavonásának mintái.",
                AuditQuestion = "Hogyan igazolja a szervezet, hogy a hozzáférések jóváhagyottak, naprakészek, és a már nem szükséges fiókokat időben megszüntetik?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-AC-02",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés i) és j) pont",
                Category = "Hozzáférés-vezérlés",
                Title = "Kiemelt jogosultságok és hitelesítés védelme",
                Description = "A kiemelt hozzáféréseket a szervezet korlátozza, megfelelően hitelesíti és ellenőrizhetővé teszi.",
                ExpectedControl = "Kiemelt fiókok elkülönítése, többtényezős hitelesítés alkalmazása a kockázattal arányosan, valamint a kiemelt műveletek naplózása és felülvizsgálata.",
                RequiredEvidence = "Kiemelt fiókok nyilvántartása, hitelesítési konfigurációk, naplózási szabályok és a kiemelt tevékenységek felülvizsgálatának jegyzőkönyvei.",
                AuditQuestion = "Milyen intézkedések akadályozzák meg a kiemelt jogosultságok jogosulatlan használatát, és hogyan ellenőrzi a szervezet ezeket?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-AC-03",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés i) pont",
                Category = "Hozzáférés-vezérlés",
                Title = "Hozzáférések időszakos felülvizsgálata",
                Description = "A szervezet rendszeresen ellenőrzi, hogy a felhasználói és rendszerszintű jogosultságok továbbra is indokoltak-e.",
                ExpectedControl = "Kockázatalapú hozzáférés-felülvizsgálat az adatok és rendszerek tulajdonosainak bevonásával, a szükségtelen jogosultságok dokumentált visszavonásával.",
                RequiredEvidence = "Felülvizsgálati ütemterv, aláírt jogosultság-felülvizsgálati jegyzőkönyvek, valamint a feltárt eltérések és javításuk nyilvántartása.",
                AuditQuestion = "Mikor és milyen gyakorisággal vizsgálják felül a jogosultságokat, és hogyan követik nyomon a felülvizsgálat során feltárt eltéréseket?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-BR-01",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés c) pont",
                Category = "Mentés és helyreállítás",
                Title = "Biztonsági mentések készítése és védelme",
                Description = "A szervezet a működés helyreállításához szükséges adatokról és konfigurációkról meghatározott rend szerint biztonsági mentést készít.",
                ExpectedControl = "A mentési kör, gyakoriság, megőrzési idő és felelősségek meghatározása; a mentések hozzáférésének korlátozása és a kockázatokkal arányos elkülönített vagy módosítás ellen védett tárolás.",
                RequiredEvidence = "Jóváhagyott mentési szabályzat, mentési feladatok konfigurációja és futási naplói, megőrzési beállítások, valamint a mentési tárhely hozzáférés-védelmének bizonyítékai.",
                AuditQuestion = "Mely rendszerekről és milyen gyakran készül mentés, ki fér hozzá a mentésekhez, és hogyan védik azokat az eredeti rendszert érintő incidensektől?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-BR-02",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés c) pont",
                Category = "Mentés és helyreállítás",
                Title = "Mentések visszaállíthatóságának tesztelése",
                Description = "A szervezet rendszeresen ellenőrzi, hogy a mentésekből az adatok és rendszerek a meghatározott célok szerint helyreállíthatók.",
                ExpectedControl = "Dokumentált, kockázatalapú visszaállítási tesztek végrehajtása, az eredmények és hibák rögzítése, valamint a javító intézkedések nyomon követése.",
                RequiredEvidence = "Visszaállítási teszttervek és jegyzőkönyvek, mért helyreállítási idők, hibajegyek és az elvégzett javítások bizonyítékai.",
                AuditQuestion = "Mikor tesztelték legutóbb a mentések visszaállítását, milyen eredménnyel, és hogyan kezelték a teszt során feltárt problémákat?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-BR-03",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés c) pont",
                Category = "Mentés és helyreállítás",
                Title = "Üzletmenet-folytonossági és helyreállítási tervek",
                Description = "A szervezet meghatározza, hogyan tartja fenn vagy állítja helyre a fontos szolgáltatásokat súlyos zavar vagy kiberbiztonsági incidens esetén.",
                ExpectedControl = "Jóváhagyott üzletmenet-folytonossági és katasztrófa-helyreállítási tervek, szerepkörök, helyreállítási prioritások és kapcsolódó kommunikációs rend meghatározása.",
                RequiredEvidence = "Folytonossági és helyreállítási tervek, üzleti hatáselemzés, kijelölt felelősök, valamint a gyakorlatok és tervfelülvizsgálatok dokumentációja.",
                AuditQuestion = "Hogyan állapítják meg a helyreállítási prioritásokat és felelősségeket, és miként igazolják, hogy a tervek működőképesek?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-IM-01",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés b) pont",
                Category = "Incidenskezelés",
                Title = "Kiberbiztonsági incidensek észlelése és kezelése",
                Description = "A szervezet dokumentált folyamat szerint észleli, bejelenti, osztályozza, kivizsgálja és kezeli a kiberbiztonsági incidenseket.",
                ExpectedControl = "Incidens-bejelentési csatorna, súlyossági besorolás, eszkalációs rend, kijelölt felelősök és a kezelés során követendő lépések meghatározása.",
                RequiredEvidence = "Incidenskezelési eljárásrend, felelősségi mátrix, bejelentési csatorna leírása, incidensnyilvántartás és anonimizált kezelési jegyzőkönyvek.",
                AuditQuestion = "Hogyan jut el egy gyanús esemény a felelősökhöz, ki osztályozza azt, és milyen lépések alapján történik a kivizsgálás és eszkaláció?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-IM-02",
                LawReference = "2024. évi LXIX. törvény 6. § (1) bekezdés e) pont és 66. §; 418/2024. (XII. 23.) Korm. rendelet 77. §; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés b) pont és 23. cikk",
                Category = "Incidenskezelés",
                Title = "Incidensek bejelentése és hatósági kapcsolattartás",
                Description = "A szervezet az alkalmazandó jogszabályi határidők és feltételek szerint jelenti a jelentős incidenseket, és kijelöli a hatósági kapcsolattartás felelőseit.",
                ExpectedControl = "A jelentős incidensek felismerésére, a bejelentési döntésre, a határidők követésére, valamint az előzetes, közbenső és záró tájékoztatások koordinálására szolgáló eljárás.",
                RequiredEvidence = "Bejelentési eljárásrend és határidő-nyilvántartás, kijelölt kapcsolattartók, valamint anonimizált bejelentések és a kapcsolódó kommunikáció dokumentációja.",
                AuditQuestion = "Ki dönt a bejelentési kötelezettségről, hogyan követik a határidőket, és hol található bizonyíték a hatósági tájékoztatások teljesítésére?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-IM-03",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés b) pont",
                Category = "Incidenskezelés",
                Title = "Incidens utáni helyreállítás és tanulságok",
                Description = "A szervezet az incidens elhárítása után helyreállítja az érintett szolgáltatásokat, és az esemény tanulságait beépíti a védelmi intézkedésekbe.",
                ExpectedControl = "A helyreállítás, gyökérok-elemzés, hatásértékelés és javító intézkedések dokumentált végrehajtása, valamint azok felelősének és határidejének nyomon követése.",
                RequiredEvidence = "Helyreállítási és incidenslezárási jegyzőkönyvek, gyökérok-elemzések, javító intézkedési nyilvántartás és a lezárás ellenőrzésének bizonyítékai.",
                AuditQuestion = "Hogyan igazolja a szervezet a szolgáltatások biztonságos helyreállítását, és miként követi nyomon az incidensekből eredő javító intézkedéseket?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-RM-01",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 1. és 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés a) pont",
                Category = "Kockázatkezelés",
                Title = "Kiberbiztonsági kockázatok azonosítása és értékelése",
                Description = "A szervezet rendszeresen azonosítja és értékeli az elektronikus információs rendszereit, adatait és szolgáltatásait érintő kiberbiztonsági kockázatokat.",
                ExpectedControl = "Dokumentált kockázatértékelési módszertan alkalmazása, a fenyegetések, sérülékenységek, hatások és valószínűségek értékelése, valamint a rendszer biztonsági osztályához illeszkedő intézkedések meghatározása.",
                RequiredEvidence = "Kockázatkezelési módszertan, eszköz- és rendszerleltár, jóváhagyott kockázatértékelések, biztonsági osztályba sorolás és a kockázatok felülvizsgálati nyilvántartása.",
                AuditQuestion = "Milyen módszerrel azonosítják és értékelik a kockázatokat, és hogyan kapcsolják össze az eredményeket a rendszerek biztonsági osztályával és a kiválasztott intézkedésekkel?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-RM-02",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 1. és 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés a) pont",
                Category = "Kockázatkezelés",
                Title = "Kockázatkezelési intézkedések és vezetői felügyelet",
                Description = "A szervezet a kockázatok kezelésére intézkedéseket határoz meg, azok végrehajtását felelőshöz rendeli, és a maradványkockázatokat felülvizsgálja.",
                ExpectedControl = "Jóváhagyott kockázatkezelési terv, intézkedésenként felelős és határidő, maradványkockázat elfogadásának dokumentálása, valamint a vezetés rendszeres tájékoztatása.",
                RequiredEvidence = "Kockázatkezelési terv, intézkedési és kockázatnyilvántartás, vezetői döntések, felülvizsgálati jegyzőkönyvek és lezárt intézkedések igazolásai.",
                AuditQuestion = "Ki hagyja jóvá a kockázatkezelési intézkedéseket és a maradványkockázatokat, és hogyan követi a vezetés a végrehajtás állapotát?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-SC-01",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés d) pont",
                Category = "Ellátási lánc biztonsága",
                Title = "Beszállítói kiberbiztonsági kockázatok értékelése",
                Description = "A szervezet a közvetlen beszállítók és szolgáltatók kiberbiztonsági kockázatait a szolgáltatás jelentőségéhez és a függőségekhez igazodóan értékeli.",
                ExpectedControl = "Kritikus beszállítók azonosítása, előzetes és időszakos kockázatértékelés, a szolgáltatás hozzáféréseinek és függőségeinek figyelembevétele, valamint a változások nyomon követése.",
                RequiredEvidence = "Beszállítói és szolgáltatói nyilvántartás, kritikalitási besorolás, kockázatértékelések, átvilágítási bizonyítékok és felülvizsgálati jegyzőkönyvek.",
                AuditQuestion = "Hogyan határozzák meg a kritikus beszállítókat, milyen kockázati szempontokat vizsgálnak, és mikor ismétlik meg az értékelést?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-SC-02",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés d) pont",
                Category = "Ellátási lánc biztonsága",
                Title = "Kiberbiztonsági követelmények szerződéses érvényesítése",
                Description = "A szervezet a beszállítókkal és szolgáltatókkal szemben támasztott, a szolgáltatáshoz kapcsolódó kiberbiztonsági követelményeket szerződésben és működési megállapodásban rögzíti.",
                ExpectedControl = "A szolgáltatás kockázatához igazodó biztonsági, incidensbejelentési, hozzáférés-kezelési, alvállalkozói és együttműködési kötelezettségek szerződéses meghatározása.",
                RequiredEvidence = "Beszállítói szerződések és mellékleteik, biztonsági követelménylisták, incidensbejelentési feltételek és a szerződéses eltérések jóváhagyásának dokumentációja.",
                AuditQuestion = "Hol rögzítik a beszállítói kiberbiztonsági elvárásokat, és hogyan ellenőrzik, hogy a szerződéses kötelezettségek teljesülnek?"
            },
            new Nis2Requirement
            {
                Code = "NIS2-SC-03",
                LawReference = "2024. évi LXIX. törvény 6. §; 7/2024. (VI. 24.) MK rendelet 2. melléklet; (EU) 2022/2555 irányelv 21. cikk (2) bekezdés d) pont",
                Category = "Ellátási lánc biztonsága",
                Title = "Beszállítói szolgáltatások és alvállalkozók felügyelete",
                Description = "A szervezet figyelemmel kíséri a kritikus beszállítói szolgáltatások biztonsági változásait, és kezeli a beszállítók, alvállalkozók vagy szolgáltatáskimaradások kockázatait.",
                ExpectedControl = "Biztonsági teljesítmény és jelentős változások felülvizsgálata, alvállalkozói lánc átláthatósága, valamint kilépési és szolgáltatásfolytonossági megoldások meghatározása.",
                RequiredEvidence = "Beszállítói felülvizsgálatok és teljesítményjelentések, alvállalkozói jegyzék, változásértesítések, szolgáltatásfolytonossági és kilépési tervek.",
                AuditQuestion = "Milyen módon értesülnek a kritikus szolgáltatást érintő beszállítói változásokról, és hogyan mérséklik az alvállalkozói vagy szolgáltatáskimaradási kockázatokat?"
            }
        };
    }

    public static List<Nis2Control> GetDefaultControls()
    {
        return GetDefaultRequirements()
            .Select(requirement => new Nis2Control
            {
                Code = requirement.Code,
                Title = requirement.Title,
                Description = requirement.Description,
                ArticleReference = requirement.LawReference
            })
            .ToList();
    }
}
