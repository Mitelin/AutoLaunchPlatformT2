# Auto Rocket Launcher 0.4.0 – Launch Platform T2

Plugin registruje samostatnou stavbu `MitelinAutoLaunchPlatformT2` jako kopii původní plošiny se stejným modelem, ikonou, receptem, pravidly odemčení a ručními ovládacími prvky. T1 se nemění. Ve výchozím stavu mod pouze čte sklady. Na výslovný pokyn může postavit a odpálit jednu raketu z označených beden; nepoužívá batoh ani neupravuje logistiku.

## Opakované odpaly: Round Robin

Výchozí režim je stále `OneShot`. Pro opakované odpaly nastav při ukončené hře v `BepInEx\config\mitelin.planetcrafter.autorocketlauncher.cfg` například:

```ini
[Automation]
Mode = RoundRobin
Plan = RocketHeat1:10,RocketPressure1:50
```

`Ctrl+Shift+F10` plán spustí nebo pozastaví. Po každém potvrzeném odpalu začne výběr u následujícího ID; zamčené rakety a rakety bez materiálu přeskočí. Pokud nemá materiál žádná, čeká na běžné doplnění beden drony. Novou raketu nezačne vyrábět, dokud předchozí automaticky vypuštěná raketa nezmizí. Ostatní podmínky (hostitel bez dalších klientů, jedna T2 na planetě, prázdná plošina) zůstávají.

Číslo je **celkový cíl daného typu pro tento uložený svět**, ne počet na jedno stisknutí. `:0` typ vypne, `:*` znamená bez limitu. Např. po 3 úspěšných odpalech z cíle 10 zbývá 7. Zvýšení cíle přidá další práci; změna pořadí ani odebrání typu dosavadní počty nevynuluje. Jednorázové a ruční odpaly se do plánu nepočítají. Po načtení hry musíš plán znovu zapnout klávesami. Log ukazuje průběh `ID dokončeno/cíl`.

Postup a poslední obsloužený typ jsou v `BepInEx\config\mitelin.planetcrafter.autorocketlauncher\slot-*.state` podle názvu save slotu, nikoli ve vanilkovém savu. Zálohuj a obnovuj společně se světem; nový svět se stejným názvem sdílí starý stav, jinak pojmenovaná kopie ho automaticky nezdědí. Pokud hra spadne mezi zaznamenáním záměru a výsledku odpalu, mod odmítne další běh plánu a vypíše soubor do logu. Neodstraňuj ho pro automatický retry; obnov odpovídající zálohu světa a stavu.

**První test plánovače:** na kopii světa nastav `Plan = RocketPressure1:1,RocketHeat1:1`, připrav nejprve jen materiál na teplotní raketu a zapni plán. Očekávání: tepelná raketa odstartuje bez čekání na tlakovou, log ukáže `RocketHeat1 1/1`. Doplň materiál na tlakovou: má odstartovat právě jednou a plán se vypne. Po reloadu ani doplnění dalších materiálů nesmí stejný plán překročit `1/1`.

## První automatický odpal v režimu OneShot

1. Zálohuj svět a použij jeho testovací kopii. Spusť hru s modem, hraj sám jako hostitel, na aktuální planetě nech jedinou T2. Plošina musí být načtená a prázdná. Ukonči režim stavění a zavři všechna herní okna.
2. Výchozí volba `[Automation] RocketId = RocketHeat1` potřebuje na ověřeném buildu `.rocket Alloy` × 2, `.rocket Cobalt` × 3 a `.rocket RocketEngine` × 1. Mod sám vždy čte skutečný recept.
3. Drž **Ctrl+Shift** a jednou stiskni **F10**. F8 patří hernímu oknu Feedback a mod na něj nereaguje. Pokud chybí materiál nebo je na plošině raketa, požadavek vyčká; stejná kombinace při čekání jej zruší. Při zahájení pokusu se požadavek vypne. Po reloadu není aktivní; další várku je třeba vyžádat znovu.
4. V logu hledej `Armed one launch`, poté `Launch confirmed by SendRocket` s ID **rakety i T2** a `charged 6 items` pro testovací recept. Po další kontrole mají zmizet přesně dvě slitiny, tři kobalty a jeden motor, ne železo. Ověř let rakety a příslušný herní účinek. Pokud log hlásí odmítnutí nebo rollback, neopakuj pokus bez kontroly obsahu a důvodu.

## Spuštění

1. Se zavřenou hrou vlož `AutoRocketLauncher.dll` do `BepInEx\plugins\AutoRocketLauncher`. Ověřená místní instalace: Windows x64, Steam build `26411416`, Unity `6000.3.2.11106207`, BepInEx `5.4.23.4`.
2. Na testovací planetě s odemčenou původní plošinou otevři nabídku stavění a postav variantu **T2**. Samotná T1 ani náhled před umístěním diagnostiku nezapnou. Postav dvě obyčejné bedny a přejmenuj obě např. na `.rocket Iron`. Použij přesné interní ID nebo jednoznačný název v aktuálním jazyce hry; velikost písmen a mezery u aliasů nerozhodují. Přesné ID má přednost při kolizi. Nesouvisející nebo zamčené předměty se nepočítají.
3. V `BepInEx\LogOutput.log` hledej `Read-only scan`, jednotlivá ID kontejnerů, `available` a řádky `recipe`. Poměr je **dostupné / požadované**. `materials ready` potvrzuje viditelnost receptu a materiál, nikoli volné místo na plošině. Neplatný název nebo chybějící inventář je v přehledu výslovně přeskočen. Stejný snímek se neloguje opakovaně.
4. V `BepInEx\config\mitelin.planetcrafter.autorocketlauncher.cfg` lze před startem nastavit `Enabled` a `IntervalSeconds` (2–300). Logistickou poptávku nastavuje hráč běžnou herní cestou.

**Raketový motor v anglické hře:** recept vypisuje interní ID `RocketReactor`, ale celý štítek `.rocket RocketReactor` se do názvu bedny nevejde. Použij `.rocket RocketEngine` (20 znaků): odpovídá hernímu názvu `Rocket Engine` bez mezery. Mod rozlišuje celé názvy, ne zkrácené prefixy; `.rocket RocketReacto` tedy správně ignoruje.

Rozsah: běžné postavené `Container*` s primárním propojeným inventářem; ne inventář hráče, vraky ani stroje. Přepočet při každém snímku pokrývá stavbu, přejmenování, přesun materiálu i dekonstrukci bez trvalé cache. Vzdálený klient neskenuje; multiplayer nebyl testován. Jiný mod měnící význam jedné inventární položky může vyžadovat samostatný adaptér.

Více T2 na stejné planetě sdílí jeden diagnostický snímek; v logu jsou ID postavených plošin. Po odstranění poslední T2 na planetě se sken zastaví při dalším intervalu. Před testem zazálohuj svět. T2 používá vlastní ID ukládané hrou: svět s postavenou T2 nenačítej bez modu; pro bezpečný návrat použij zálohu před stavbou. Podpora multiplayeru ani přežití reloadu na reálném světě nejsou otestované.

## Build a test (Windows PowerShell, z kořene workspace)

```powershell
$env:PLANET_CRAFTER_DIR = 'F:\Games\steamapps\common\The Planet Crafter'
$msbuild = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
& $msbuild .\AutoRocketLauncher\AutoRocketLauncher.csproj '/t:Build;Test' /nologo
```

Projekt používá lokální reference hry, frameworkový MSBuild a jeho C# kompilátor; nepotřebuje NuGet ani stažení herních DLL. Výstup: `bin\Release\AutoRocketLauncher.dll`. Cíl `Test` prověřuje pravidla jmen, součty a požadavky receptu bez spuštění hry. Build sám hru nespouští ani nepřepisuje instalaci.

**Test na světě:** vlož 2 Iron + 1 Cobalt do první železné bedny, 1 Iron do druhé a další Iron do neoznačené bedny. Očekávání: `available Iron: 3`, Cobalt v železné bedně se nepočítá. Přejmenuj první na `.rocket Cobalt`: očekávej Iron 1, Cobalt 1. Přejmenuj ji na `.rocket Neznamy`: očekávej varování v přehledu a žádný Cobalt. Odeber druhou bednu: po dalším snímku nesmí být její železo dostupné. Porovnej alespoň jeden odemčený recept s nabídkou vanilkové plošiny včetně opakovaných surovin; zkontroluj, že obsah ani požadavky logistiky se testem nezměnily. Testovací svět nebyl součástí ověření startu v menu.

## Co je ověřeno

- **M1:** skutečný start `Auto Rocket Launcher 0.1.0` přes BepInEx i vstup do `Update` v menu ověřeny na místní instalaci.
- **M2:** `WorldObjectsHandler.GetConstructedWorldObjects()` → `WorldObject.GetText()`, `GetPlanetHash()`, `GetLinkedInventoryId()` → synchronní `InventoriesHandler.GetInventoryById(int)` → `Inventory.GetInsideWorldObjects()`. Porovnávají se interní `Group.GetId()` se skutečným obsahem. `IResourceProvider` vystavuje pouze množství a kontrolu požadavků, takže budoucí T2 nemusí znát jména beden.
- **M3:** podle místní `UiWindowCraft.CreateGrid` je zdrojem `GroupsHandler.GetGroupsItem()`, nikoli seznam staveb. Výběr používá `CanBeCraftedIn(DataConfig.CraftableIn.CraftRocket)` a `GetCraftedInWorld()`, ne název začínající „Rocket“. Podmínky viditelnosti respektují odemčení, planetu, skryté recepty a nastavení hry. `GetRecipe().GetIngredientsGroupInRecipe()` se seskupuje podle ID.
- **Test hráče, Prime, 30. 11. 2026 (0.2.0):** hráč postavil T2 a ohlásil úspěšný ruční odpal. Log nezávisle potvrdil přechod od čekání na T2 ke skenu, potom nalezení prázdné `.rocket Iron` a po vložení `available Iron: 3` (0 jiných/zamčených). Sken načetl 21 receptů stanice; žádný zatím neměl kompletní sadu materiálů. Ruční odpal není potvrzením automatického odpalu.
- **Test úplného receptu, stejný svět:** při `Alloy 2/2, Cobalt 2/3, RocketReactor 1/1` byl `RocketHeat1` správně označen `missing materials`. Po přidání jediného kobaltu log potvrdil `recipe RocketHeat1: materials ready; Alloy 2/2, Cobalt 3/3, RocketReactor 1/1`. Motor se načetl z bedny `.rocket RocketEngine`. Ověřeno vyhodnocení receptu, nikoli automatická výroba nebo odpal.
- **T2:** při inicializaci `StaticDataHandler.LoadStaticData` se registruje samostatná definice a prefab, nikoli nová položka nad stejným klíčem prefabu. Test v Unity nad reálným stavebním katalogem potvrdil název `Launch Platform T2`, shodu všech 9 ingrediencí, samostatné mapování T1 a T2 a přítomnost komponent craftingu i odpalu v instanci kopie. Nešlo o test umístění do hráčova světa.
- **M4, jednorázový režim:** místo `CraftManager.TryToCraftInWorld` (kontroluje batoh) používá adaptér stejné hostitelské operace pro vytvoření a umístění světového objektu. Před platbou ověří identitu rakety v místě odpalu, dočasně vyjme přesné instance ingrediencí a očekává `SendRocket() == true`. Při odmítnutí zruší vlastní raketu a vrátí vyjmuté instance; při úspěchu dokončí platbu a volá vanilkové `IgniteRocket()`. Ve verzi 0.3.1 hráč potvrdil automatický odpal, vanilkový herní účinek a odmítnutí dalšího odpalu bez surovin.
- **M5, Round Robin:** automatické testy ověřily přeskočení nedostupného typu, pořadí po reloadu, limity 10/50, neomezené odpaly, oddělené sloty, nezapočtení odmítnutého startu a blokování při nejasném výsledku. Ve hře ověřeno načtení 0.4.0 s vypnutou automatikou. Celá víceraketová série v živém světě ještě není ověřená. Prioritní režimy ani multiplayer nejsou podporované.

Technické reference (zkoumány pro orientaci, kód není převzatý): [AutoStore](https://github.com/akarnokd/ThePlanetCrafterMods/tree/e90edc20140278aee4a2ece2c62d9b630a2c9790/CheatAutoStore), [AutoLaunchRocket](https://github.com/akarnokd/ThePlanetCrafterMods/tree/e90edc20140278aee4a2ece2c62d9b630a2c9790/CheatAutoLaunchRocket), [CraftingEnabler](https://github.com/John-K/PlanetCrafterMods/tree/d31040e040d7304f2aeec5a262ee367879628edc/CraftingEnabler), [FixRocketReturn](https://github.com/mcnicki2002/PlanetCrafterMods/tree/f8b0ea4af3dadac093161d3862bc390bdd2f54fd/FixRocketReturn) (jiný druh rakety, ne potvrzení běžného startu).
