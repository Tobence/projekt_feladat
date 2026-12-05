## Remélem a fos AI megértette amit mondtam neki mert 3x próbáltam vele megíratni hogy mit változtattam meg :)

# Mit változtattam?

- Naplózást tettem a fontos lépésekhez, például a feltöltéshez, a szakértői döntésekhez és az exporthoz.
- Bővítettem a felületet az AI-megállapítások és a hiányosságok szakértői átnézésével.
- Letölthető Markdown- és CSV-jelentést adtam hozzá.

Azért tettem bele a naplózást és a szakértői ellenőrzést, hogy az NIS2-felkészülés lépéseit később is vissza lehessen nézni. Az AI javasol, a végső döntést viszont a szakértő hozza meg.

Az auditnaplózást és az exportot külön szolgáltatásba raktam, hogy könnyebb legyen őket karbantartani. A meglévő bejelentkezést és feltöltést nem írtam át, az exportokra pedig rátettem a szakértői ellenőrzésre figyelmeztető szöveget.

A build sikeres volt, az API-t ideiglenes SQLite-adatbázissal ellenőriztem. Az `appsettings.json` alapból a helyi `docreviewer.db` fájlt állítja be; külön éles adatbázist nem csináltam

## Módosított fájlok

**API**
- `DocReviewer.Api/Program.cs` — új végpontok és szolgáltatásregisztráció.
- `Services/Nis2ReviewAppService.cs` — elemzés és szakértői munkafolyamat.
- `Services/PerplexityNis2ReviewService.cs` — strukturált AI-válaszok és validálás.
- `Services/DbInitializer.cs`, `Services/Nis2Catalog.cs` — migrációk és NIS2-adatkatalógus.
- `Services/Nis2AiReview.cs`, `Services/ReviewWorkflowRequests.cs` — adatmodellek.
- `Services/AuditLogService.cs`, `Services/ExportService.cs` — auditnapló és jelentésexport.
- `DocReviewer.Api.http` — API-példakérések.

**Adatbázis**
- `Models/AppDbContext.cs` — új entitások és kapcsolatok.
- `Models/AppDbContextFactory.cs` — migrációs eszközök támogatása.
- `Migrations/20261204210357_AddStructuredNis2ReviewAndGapPlan.cs` — új adatbázis-migráció.
- `Migrations/20261204210357_AddStructuredNis2ReviewAndGapPlan.Designer.cs`, `Migrations/AppDbContextModelSnapshot.cs` — EF Core modellmetaadatok.

**Frontend**
- `Frontend/index.html` — hiányossági terv, export és auditnapló felülete.
- `Frontend/app.js` — megjelenítés és API-hívások.
- `Frontend/style.css` — az új felületek stílusai.

## Jelenlegi állás
1. Az alkalmazás induláskor migrálja az adatbázist, majd szükség esetén feltölti a NIS2-katalógust.
2. A dokumentumvizsgálat a követelményeket és kontrollokat használja; az AI strukturált megállapításai a forrást, bizonytalanságot és megbízhatóságot is tartalmazzák.
3. A felhasználó hiányossági és intézkedési tervet generálhat. Az eredmény tervezet marad, amíg szakértő nem vizsgálja felül.
4. A szakértő jóváhagyhatja vagy elutasíthatja a megállapítást, megjegyzéssel; a hiányosságnál végleges súlyosságot és jóváhagyási állapotot rögzíthet.
5. A jelentés Markdown vagy CSV formátumban tölthető le. A jelentés, a szakértői műveletek és az AI-folyamatok auditálhatók.

## Javított problémák

- `DocReviewer.Api/Program.cs`: hiányoztak az API modelljeihez, szolgáltatásaihoz, az EF Core SQLite-bővítményéhez és a JWT-kulcsokhoz szükséges using direktívák. Emiatt a projekt nem fordult le (35 fordítási hiba). A szükséges névterek bekerültek.
- `DocReviewer.Api/Services/Nis2ReviewAppService.cs`, `Models/AppDbContext.cs` és `Migrations/20261205172429_PersistReviewAnalysisLists.cs`: a hiányzó elemek, kérdések és javasolt intézkedések csak az elemzés létrehozásakor voltak láthatók; újratöltés vagy szakértői művelet után elvesztek. Az értékek most adatbázisba kerülnek, ezért a vizsgálat későbbi lekérésekor is megmaradnak.
- `DocReviewer.Api/Services/Nis2ReviewAppService.cs`: ugyanahhoz a vizsgálathoz ismételten kérve a hiányossági tervet az alkalmazás újabb, ismétlődő tételeket hozott létre. Ha már van terv, a végpont most a meglévő tételeket adja vissza.
- `DocReviewer.Api/Program.cs`: a felület 50 MiB-os feltöltést ígért, de a Kestrel alapértelmezett kérésméret-korlátja ennél kisebb volt. A kéréskorlát most 55 MiB, hogy a fájl mellett a multipart űrlap adatai is beleférjenek.
- `DocReviewer.Api/Services/ExportService.cs`: a CSV első, figyelmeztető sora nem az oszlopok számához igazodott, és a táblázatkezelőkben képletként értelmezhető szöveg kerülhetett az exportba. A figyelmeztetés most szabályos, azonos oszlopszámú sor; a képletnek tűnő cellák aposztrófot kapnak.
- `DocReviewer.Api/Program.cs`: a `Jwt:Key` hiánya miatt a fejlesztői példány nem indult el, mert a User Secrets minden fejlesztő gépén külön van. Fejlesztői módban most induláskor véletlen, csak memóriában élő kulcs készül (a tokenek újraindítás után érvénytelenné válnak); más környezetben továbbra is legalább 32 bájtos, konfigurált titok szükséges. Titok nincs a forráskódban.

## Helyi konfiguráció

Fejlesztői módban a JWT-titok beállítása nem kötelező. Ha azt szeretnéd, hogy az alkalmazás újraindítása után is érvényesek maradjanak a tokenek, állíts be saját, legalább 32 bájtos titkot. Az AI-elemzéshez külön Perplexity API-kulcs szükséges. Éles környezetben mindkettőt környezeti változóval vagy titokkezelővel add meg. Például:

```powershell
dotnet user-secrets set "Jwt:Key" "<legalább 32 bájtos véletlen titok>" --project .\DocReviewer.Api\DocReviewer.Api.csproj
dotnet user-secrets set "Perplexity:ApiKey" "<Perplexity API-kulcs>" --project .\DocReviewer.Api\DocReviewer.Api.csproj
```

A teljes alkalmazás indítása a repository gyökeréből: `.\start.ps1`. Fejlesztői módban ez elindítja az API-t, kiszolgálja a Frontend mappát a `http://localhost:5000` címen, megnyitja az alapértelmezett böngészőt, és kiírja az ideiglenes JWT-kulcsot, ha automatikusan generálta. Az OpenAPI leírás címe: `http://localhost:5000/openapi/v1.json`.

## Remélem a fos AI megértette amit mondtam neki mert 3x próbáltam vele megíratni hogy mit változtattam meg :)(part2)
Vigyázz itt minden AI Generált tehát borzalmas <3

