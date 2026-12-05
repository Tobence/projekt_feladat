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
- `Services/OpenAiCompatibleNis2ReviewService.cs` — providerfüggetlen, strukturált AI-válaszok és validálás.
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

## Demo megfelelőségi és felülvizsgálati fejlesztések

- Regisztrációnál a backend és a frontend is szigorú e-mail-formátumot és az `Auth:AllowedEmailDomains` konfigurációban felsorolt domaineket ellenőrzi. Az ÁSZF és az adatkezelési tájékoztató elfogadása kötelező, verziója és időpontja auditnaplóba kerül.
- A felület DEMO-jelzést, feltöltés előtti figyelmeztetést és magyar ÁSZF-, adatkezelési, valamint NIS2/AI-jogi tájékoztató modális ablakokat tartalmaz. Ezek jelzik a helyi tárolást és a külső AI-szolgáltató felé történő adattovábbítást is.
- Az elemzési eredmények összecsukható panelekbe kerültek. A szakértői felülvizsgálat egy tételes, szűrhető léptető: sikeres mentés után a következő függő tételre vált.
- A hiányosságok döntése, megjegyzése és felülvizsgálati ideje külön mezőben, új EF Core-migrációval menthető; az elutasított döntés így nem keveredik össze a függőben lévővel. Az exportok ezeket az adatokat is tartalmazzák.
- Az alapértelmezett AI-modell Gemini 3.5 Flash-Lite lett. A Beállításokban az elérhető alacsony késleltetésű Gemini Flash és Flash-Lite modellek választhatók; a váltás azonnal, a következő AI-kéréstől, szerver-szinten érvényes, újraindításkor pedig visszaáll az `Ai:Model` konfigurációra.
- A Gemini 4 Live (`gemini-4-live`) nem került a dokumentumelemző modellválasztójába: a Gemini Live API valós idejű audio/WebSocket felület, és nem támogatja a jelenlegi strukturált JSON-alapú elemzést. A dokumentumértékeléshez Gemini 4 Hydrogen használható az OpenAI-kompatibilis Chat Completions végponton.
- A Gemini dokumentumelemzési kérések alacsonyabb gondolkodási szintet használnak, és a kapcsolat megszakadása vagy átmeneti 5xx/timeout válasz esetén az API egyszer, újratervezett HTTP-kéréssel próbálkozik újra. Ezt követően egyértelmű hibát ad vissza.
- A modellválasztó a kulcshoz elérhető, szöveges Gemini Flash és Flash-Lite változatokat tartalmazza; az audio-, képgeneráló és TTS-modellek kimaradnak, mert nem illenek a JSON chat végponthoz. A Gemini 3.5 Flash-Lite ténylegesen ellenőrizve lett a Chat Completions JSON módban.
- A Beállítások menü Fiók, Megjelenés, AI-modell, Korábbi elemzések és Jelszó módosítása részei külön lenyitható almenük. Az előzménylista belső görgetősáv nélküli; egy elem kiválasztása a jelenlegi eredményoldalon tölti vissza az elemzést.
- A „Hiányossági terv készítése” gomb a NIS2-követelményhez kapcsolt megállapításokból készít szakértői ellenőrzésre váró intézkedési tervezetet. Meglévő terv esetén azt tölti vissza, kapcsolt megállapítás hiányában pedig letiltott állapotban marad és megmagyarázza, miért.
- A szakértői felülvizsgálati kártya állandó magasságú; a hosszabb tétel tartalma a kártyán belül görgethető. Az Előző/Következő navigáció rögzített oszlopelrendezésben marad, így a gombok helye nem változik tételenként.

## Javított problémák

- `DocReviewer.Api/Program.cs`: hiányoztak az API modelljeihez, szolgáltatásaihoz, az EF Core SQLite-bővítményéhez és a JWT-kulcsokhoz szükséges using direktívák. Emiatt a projekt nem fordult le (35 fordítási hiba). A szükséges névterek bekerültek.
- `DocReviewer.Api/Services/Nis2ReviewAppService.cs`, `Models/AppDbContext.cs` és `Migrations/20261205172429_PersistReviewAnalysisLists.cs`: a hiányzó elemek, kérdések és javasolt intézkedések csak az elemzés létrehozásakor voltak láthatók; újratöltés vagy szakértői művelet után elvesztek. Az értékek most adatbázisba kerülnek, ezért a vizsgálat későbbi lekérésekor is megmaradnak.
- `DocReviewer.Api/Services/Nis2ReviewAppService.cs`: ugyanahhoz a vizsgálathoz ismételten kérve a hiányossági tervet az alkalmazás újabb, ismétlődő tételeket hozott létre. Ha már van terv, a végpont most a meglévő tételeket adja vissza.
- `DocReviewer.Api/Program.cs`: a felület 50 MiB-os feltöltést ígért, de a Kestrel alapértelmezett kérésméret-korlátja ennél kisebb volt. A kéréskorlát most 55 MiB, hogy a fájl mellett a multipart űrlap adatai is beleférjenek.
- `DocReviewer.Api/Services/ExportService.cs`: a CSV első, figyelmeztető sora nem az oszlopok számához igazodott, és a táblázatkezelőkben képletként értelmezhető szöveg kerülhetett az exportba. A figyelmeztetés most szabályos, azonos oszlopszámú sor; a képletnek tűnő cellák aposztrófot kapnak.
- `DocReviewer.Api/Program.cs`: a `Jwt:Key` hiánya miatt a fejlesztői példány nem indult el, mert a User Secrets minden fejlesztő gépén külön van. Fejlesztői módban most induláskor véletlen, csak memóriában élő kulcs készül (a tokenek újraindítás után érvénytelenné válnak); más környezetben továbbra is legalább 32 bájtos, konfigurált titok szükséges. Titok nincs a forráskódban.

## Helyi konfiguráció

## Providerfüggetlen AI-elemzés

A Perplexity-integrációt OpenAI-kompatibilis `Ai` konfiguráció váltotta fel. Alapértelmezésben Gemini API-t és a gyors, alacsony költségű `gemini-3.5-flash-lite` modellt használja; a Beállítások menüből a következő AI-kérésekhez választható modell. A szövegkinyerés PDF, DOCX, TXT és Markdown fájlokat támogat. A dokumentumelemzés összefoglalót, becsült pontszámot, megállapításokat és szakértői jóváhagyásra váró hiányossági tervet ment. A teljes elemzés újrafuttatása új vizsgálati verziót hoz létre, a korábbi előzmények megtartásával.

Az AI JSON-válaszát kiegyensúlyozott kapcsos zárójelek alapján nyerjük ki, így a magyarázó előszöveg, a kódkerítés és az idézett szövegekben szereplő kapcsos zárójelek nem rontják el a feldolgozást. A mezőnevek kis- és nagybetűtől függetlenek, az ismétlődő kulcsok továbbra is hibának számítanak. Az elvárt mezők típusát ellenőrizzük; az ismeretlen, extra mezők nem akadályozzák a mentést, az oldalszám nélküli megállapítások `location` mezője hiányozhat vagy `null` lehet. A csonka, tokenkorlátba ütköző válasz felismerhető hibát ad, a formátumhiba pedig egy javító utasítással egyszer újrapróbálható.

Regisztrációnál a rendszer ellenőrzi az e-mail-cím formátumát, és elutasít néhány ismert teszt- és eldobható domaint. E-mailes megerősítés nincs beállítva, ezért a postaláda tulajdonjogát nem ellenőrzi. Az új jelszó legalább 12 karakteres, kis- és nagybetűt, számot és különleges karaktert tartalmaz; ez alkalmazásszintű alapkövetelmény, nem önmagában a jogszabályi megfelelés igazolása. A Beállítások menüből elérhető a felhasználó elemzési előzménye, a jelszó módosítása és a megjegyzett sötét/világos téma.

Ha az AI-szolgáltató válasz nélkül lezárja a kapcsolatot, az API egyszer automatikusan újrapróbálkozik; ha a hiba ezután is fennáll, próbáld a Gemini 3.5 Flash-Lite modellt vagy rövidítsd a dokumentumot, illetve ellenőrizd a proxy/VPN beállítását.

Az API-kulcsot ne tedd az `appsettings.json` fájlba. A bejelentkezett felhasználó a Beállítások > Saját AI API-kulcs részen is megadhatja a saját kulcsát; ezt az alkalmazás titkosítva tárolja, és a felhasználó AI-kéréseinél a szerveroldali kulcs helyett használja. A saját kulcs törlése után ismét a szerveroldali kulcs érvényes, ha van ilyen beállítva. Fejlesztéshez továbbra is használható User Secrets, telepített környezetben pedig az `Ai__ApiKey` környezeti változó. A JWT-titok fejlesztői módban továbbra is automatikusan generálódik. Ha újraindítás után is érvényes tokeneket szeretnél, állíts be saját, legalább 32 bájtos JWT-titkot:

```powershell
dotnet user-secrets set "Jwt:Key" "<legalább 32 bájtos véletlen titok>" --project .\DocReviewer.Api\DocReviewer.Api.csproj
dotnet user-secrets set "Ai:ApiKey" "<Gemini API-kulcs>" --project .\DocReviewer.Api\DocReviewer.Api.csproj
```

A teljes alkalmazás indítása a repository gyökeréből: `.\start.ps1`. Fejlesztői módban ez elindítja az API-t, kiszolgálja a Frontend mappát a `http://localhost:5000` címen, megnyitja az alapértelmezett böngészőt, és kiírja az ideiglenes JWT-kulcsot, ha automatikusan generálta. Az OpenAPI leírás címe: `http://localhost:5000/openapi/v1.json`.

Fejlesztői módban két nyilvános tesztfiók jön létre automatikusan a `DocReviewer.Api/appsettings.Development.json` beállításai alapján:

| E-mail | Jelszó | Authenticator |
|---|---|---|
| `demo-user@example.test` | `Demo-User-2026!` | Kikapcsolva |
| `demo-reviewer@example.test` | `Demo-Reviewer-2026!` | Kikapcsolva |

Ezek a nyilvános belépési adatok kizárólag helyi fejlesztői tesztelésre valók; ne használd őket éles környezetben vagy bizalmas dokumentumokkal. A seedelés csak `Development` környezetben engedélyezett, és csak a még nem létező fiókokat hozza létre.

## Authenticator-alapú kétlépcsős hitelesítés

- Regisztrációkor választható a TOTP-kompatibilis authenticator beállítása; kihagyható, és később a Beállítások menüből is bekapcsolható. Authenticator nélküli fiók jelszóval jelentkezik be, bekapcsolt authenticator esetén a jelszó után 6 számjegyű kód szükséges.
- A rendszer helyben generált, nagy kontrasztú QR-kódot jelenít meg; ha a beolvasás nem sikerül, a kézi beállítókulcs is használható. E-mail-kódot nem küld. A kód legfeljebb egyszer használható fel; öt hibás próbálkozás 15 percre zárolja a kétlépcsős hitelesítést.
- A TOTP-ellenőrzés legfeljebb két 30 másodperces időablaknyi órakülönbséget tolerál; hibánál a felület az új kód kivárását és az automatikus időszinkron ellenőrzését javasolja.
- Függő beállításnál új QR-kód kérhető: a szerver lecseréli az adatbázisban védetten tárolt titkot, és az előző QR-kódot érvényteleníti.
- A Beállítások > Kétlépcsős hitelesítés menüből a bejelentkezett felhasználó a jelenlegi jelszava megadásával beállíthatja vagy lecserélheti az authenticatorát. Cserekor a korábbi kulcs az új kulcs TOTP-kóddal történő megerősítéséig érvényben marad.
- A QR-kód authenticator-bejegyzésében rövid kulcsazonosító különbözteti meg az új kulcsot a korábban beolvasott, már érvénytelen QR-októl; a beállítófelület csak az aktív azonosítóhoz tartozó kód használatát kéri.
- Izolált SQLite-adatbázissal ellenőrizve: az új authenticator-kód elfogadása elmenti a titkosított kulcsot, majd egy következő időablak kódjával a jelszó + TOTP bejelentkezés is sikeres.
- A titkos authenticator-kulcs védett formában kerül az SQLite-adatbázisba. A regisztrációs és bejelentkezési kihívások egyszer használatosak és rövid élettartamúak.
- A `20261205215715_AddAuthenticatorTwoFactor` és `20261205215817_AddAuthenticatorLockout` EF Core-migrációk adják hozzá az authenticator-adatokat és a zárolási állapotot a felhasználói rekordhoz.

## Remélem a fos AI megértette amit mondtam neki mert 3x próbáltam vele megíratni hogy mit változtattam meg :)(part2)
Vigyázz itt minden AI Generált tehát borzalmas <3

