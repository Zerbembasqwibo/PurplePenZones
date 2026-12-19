// Zones and corridors for PurplePen (PurplePenZones fork).
// The order to work in, shown under Zoner och stråk › Arbetsgång.

namespace PurplePen.Zones
{
    public static class ZoneWorkflow
    {
        public const string Title = "Arbetsgång för zoner, stråk och startplatser";

        public const string Text =
@"Arbetsgången nedan följer menyn Zoner och stråk. Steg 1–3 behövs för det mesta som kommer sedan; resten kan göras i den ordning som passar.

1. KARTA OCH ARENA
   • Öppna kartan. Områden som inte får beträdas (520), vägar och körvägar (502–504) läses in från kartfilen.
   • Rita arenan: Zon › Arena. Vägen till startplatserna mäts från arenans närmaste kant.

2. ZONER
   • Rita viltzoner, förbjudna områden, parkeringar och andra zoner (Zon, Parkering längs väg).
   • Förbjudna områden och snitslade viltzoner (709) kommer med på tävlingskartan; resten bara på skärmen och planeringskartan.

3. KLASSER
   • Klasser och färger…: Fyll i svensk klassmall eller Fyll i O-Ringens klasser. Färgen styr vilket stråk klassen hör till.
   • Banlängder från km-tid…: ange km-tid för en klass i terrängen, så räknas riktlängder ut för alla.

4. STARTPLATSER
   • Lägg ut PurplePens vanliga starter (Lägg till › Start), en för varje startplats.
   • Startplatser…: välj startnummer (eller Fyll i O-Ringens startplatser), namn och klasser för varje start.
   • Kontrollera vägen från arenan; böj den på kartan med Ändra form om den inte går fågelvägen.

5. STRÅK
   • Rita stråk i klassernas färger (Stråk), och lägg ut Start för stråk och Mål för stråk – gärna på samma plats som PurplePens start och mål.
   • Kortaste vägen i stråket visas med längd och riktlängd.

6. BANOR
   • Lägg banorna i PurplePen som vanligt, inom stråken.
   • Koppla klasserna till banorna i Klasser och färger. Klassens bana ska börja vid klassens startplats.

7. KONTROLL
   • Kontrollera banor mot stråk…: kontroller utanför stråket, sträckor genom förbjudet område, banlängd, startplats, vätska, smala partier.
   • Med Visa varningar på kartan syns problemen för den bana som visas.

8. RADIO, FÖRVARNING OCH VÄTSKA
   • Radio, förvarning och vätska…: förslag på online-, radio- och förvarningskontroller och vätska. Regler… ändrar profilen.
   • Lägg ut förslagen som funktionsplatser, så syns de på planeringskartan.

9. UTSKRIFTER
   • Skapa planeringskarta (PDF)… – tydligt märkt EJ TÄVLINGSKARTA.
   • Materiallista snitsel… – snitsel per zon, spurtfålla och annat du lägger till.

Översikt över zoner och stråk… listar allt som finns, med Visa, Egenskaper och Ta bort.";
    }
}
