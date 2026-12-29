// The signs of the real shops of Grosseto: names and streets from OpenStreetMap and public business listings.
// Drawn anew: colours and kind of lettering recall the real ones where they are known, but no logo or photo is copied.
// Each row: name | text on the sign | small text | street inside the walls, or nothing for a shop elsewhere in town | look | font | background | letters
// Looks: board, flat, box (white light box), neon, gold, relief, bands, wood, oval. After a change: node tools/signs.mjs, then tools/Ads/render.ps1.
const SIGNS = `
Farmacia Severi|SEVERI|Farmacia · Piazza Dante|Piazza Dante|box|geo|#f4f7f2|#4f9a3a
Canapone|Canapone|RISTORANTE|Piazza Dante|flat|gab|#ece6d6|#26231f
13 Gobbi Pub|13 GOBBI|PUB since 1979|Via Mazzini|flat|bac|#efe9dc|#5a3a26
Bistrot 19|BISTROT 19||Via Goldoni|bands|bah|#d9ddd9|#1f2423
Comix Café|Comix Café||Piazza San Michele|box|mvb|#fbf6f4|#c8202c
Caffè Ricasoli|Caffè Ricasoli||Strada Ricasoli|bands|scr|#201c1a|#efe6cf
Caffé Carducci|Caffè Carducci|dal mattino all’aperitivo|Corso Carducci|oval|pal|#4a2418|#f0d9a8
Al numero nove|al numero nove||Via Aldobrandeschi|flat|sel|#3f4a44|#f2efe4
Archetto Pizza Taxi|L’Archetto|PIZZA TAXI|Via Garibaldi|board|com|#b5281f|#ffe9b0
Bar Gallery Cafe|GALLERY|bar cafè|Corso Carducci|neon|bah|#14161c|#ff8fc7
Capolinaro|CAPOLINARO||Corso Carducci|wood|imp|#8a5a34|#fff0cf
Farmacia Billi|FARMACIA BILLI||Corso Carducci|box|fra|#f7faf7|#0c7a43
Gamepeople|GAMEPEOPLE|videogiochi|Via Goldoni|neon|cas|#101426|#6fe08a
Hotel Bastiani|Grand Hotel Bastiani||Via Fulcieri Paulucci di Calboli|gold|lib|#1c2530|#d9b563
I Borgia|I BORGIA|ristorante|Via Mazzini|gold|cam|#4a1018|#e0bd6c
Il Mattarello|il Mattarello|pasta fresca|Via Mazzini|board|pri|#f0e0b8|#7a4a1c
Il Melograno|Il Melograno|ristorante|Via Goldoni|flat|con|#7d1f2d|#f6dcc4
Irish Soul Pub|IRISH SOUL|PUB|Via Mazzini|wood|alg|#17402a|#e8c65a
JAB|JAB|night|Via Mazzini|neon|abk|#0d0d12|#7fd4ff
L'Etrusco|L’ETRUSCO|ristorante pizzeria|Via dell'Unione|board|syl|#a5532b|#2a1610
L'uva e il malto|l’uva e il malto||Via Mazzini|flat|can|#4b2745|#e9d9a6
La bocca della verità|La bocca della verità|ristorante|Piazza del Duomo|relief|tim|#cbbfa6|#5b4a33
La Luna|La Luna|gioielli|Corso Carducci|gold|gab|#141a33|#e8dcae
Poke Flash|POKE FLASH||Piazza Dante|box|rub|#fdf6ee|#ef6a4a
QB - Bar Libreria|QB|bar libreria|Piazza Randolfo Pacciardi|flat|cou|#ede7da|#222222
rudeness|rudeness|street wear|Strada Paglialunga|flat|ink|#151515|#f4f4f4
San Martino Café|San Martino Café||Via San Martino|bands|sit|#23405a|#f5e7c8
Sol caffé|Sol caffè||Via Mazzini|oval|tre|#e8a024|#5a2410
Teatro degli Industri|TEATRO DEGLI INDUSTRI||Via Mazzini|relief|lib|#d9cba8|#7a2320
Negozi Poli|Poli|dal 1911|Corso Carducci|box|sel|#f8f8f6|#1b1b1b
Centro Confezioni Poli|CENTRO CONFEZIONI POLI||Corso Carducci|flat|ver|#22365c|#ffffff
Ottica Ballerini|OTTICA BALLERINI|dal 1955|Corso Carducci|relief|bah|#e2d6bb|#a32b24
Boutique Silia|SILIA|boutique since 1945|Corso Carducci|gold|tim|#f1ebe0|#a8812f
Parronchi|PARRONCHI|uomo|Corso Carducci|flat|cam|#1f2a26|#d8d2c0
Galleria Carducci|Galleria Carducci||Corso Carducci|board|sit|#e6e0d2|#6b2130
La Boutique Santini|SANTINI|la boutique|Corso Carducci|flat|cor|#b59a83|#ffffff
Number One Ciao Ciao|Number One|ciao ciao|Corso Carducci|box|seb|#ffffff|#d3245c
Gioielleria Stoppa|Stoppa|gioielleria|Corso Carducci|gold|pal|#0f2f2b|#dcc27a
Mirolli|Mirolli|gioielleria|Corso Carducci|flat|scr|#0f0f10|#f4f4f0
Genius|GENIUS|gioielli|Corso Carducci|neon|sel|#1a1420|#ffe08a
Ghizlan|Ghizlan|abbigliamento|Corso Carducci|flat|gab|#7a3557|#fbe6ef
Distribuzione Preziosi|Distribuzione Preziosi|oro e argento|Corso Carducci|gold|con|#2a2a2e|#e6c76a
Bar del Corso|BAR DEL CORSO||Corso Carducci|box|imp|#fff8e6|#b0241e
Tabaccheria Sartini|SARTINI|T · tabacchi · lotto|Corso Carducci|board|abk|#123a7a|#ffffff
Tabaccheria Olivieri|Olivieri|T · sali e tabacchi|Corso Carducci|flat|geo|#1b2a44|#f2c94c
Cartoleria Guastini|Cartoleria Guastini||Corso Carducci|wood|syl|#2f4a3a|#f3e8c9
I Cosimi|I COSIMI|abbigliamento|Corso Carducci|bands|fra|#8c1f2a|#ffffff
Camarri|Camarri|calzature dal 1916|Via San Martino|gold|sma|#3a2218|#ead9b8
Invidia|INVIDIA|dal 1973|Via San Martino|flat|bac|#2d5a3a|#f0f3e6
Borderline|borderline||Via San Martino|flat|cas|#e9e9e6|#1e1e1e
Mimì|Mimì||Via San Martino|oval|scr|#f3c9d3|#8a2346
Baby Boom|BABY BOOM|outlet bimbi|Via San Martino|box|com|#fff9e3|#2a86c8
Profumeria Abbate|Abbate|profumeria|Via San Martino|gold|lib|#3b2350|#e7d3a0
Enoteca Gustangolo|Gustangolo|enoteca|Via San Martino|wood|can|#5b1f2c|#f1dfb0
Erboristeria Pacini|Erboristeria Pacini||Via Aldobrandeschi|board|gab|#dfe6c8|#355a2a
The Rich|THE RICH||Via Aldobrandeschi|gold|abk|#111111|#cfae5b
Profumeria Severi|Profumeria Severi||Piazza Dante|flat|pal|#e9dcea|#5a2a66
Enoteca Dante|DANTE|osteria enoteca|Piazza Dante|relief|syl|#c9b48e|#6a1d1d
Jockey|Jockey||Piazza Dante|board|tim|#1f4a34|#f0e2ba
Mauro of Rome|Mauro of Rome|parrucchiere|Piazza Dante|flat|sit|#30343a|#e8b7a0
Vineria da Romolo|da Romolo|vineria|Strada Vinzaglio|wood|pri|#6a4326|#fbeed0
Hungry Years|HUNGRY YEARS|birreria|Strada Vinzaglio|board|imp|#1a1a1a|#f0a72a
Il Canto del Gallo|Il Canto del Gallo|taverna|Via Mazzini|board|ink|#f2e3bd|#a02a1a
Loft Enoteca Urbana|LOFT|enoteca urbana|Via Mazzini|neon|bac|#1f1d1b|#ffb066
Biagiotti|Biagiotti & Figli|gioiellieri|Via Mazzini|gold|cam|#26303c|#dfc78a
Bernabei|BERNABEI|oreficeria|Via Mazzini|gold|cor|#3b1f1f|#e8c987
Ristorante ai Bastioni|Ai Bastioni|ristorante|Via Mazzini|relief|con|#b8a684|#3c2c1c
Giulia|Giulia|abbigliamento|Strada Ricasoli|flat|gab|#f4e3da|#a43a5a
Coccole & Cioccolato|Coccole & Cioccolato|gelateria|Strada Ricasoli|oval|mvb|#5a2f1e|#fbd9b8
Ottica Ricasoli|OTTICA RICASOLI||Strada Ricasoli|box|tre|#f5fafc|#1c6fa0
Camarri Nino|Camarri Nino|calzature|Strada Ricasoli|flat|bio|#c8a06a|#35200f
Cantina di Piazza del Sale|Cantina di Piazza del Sale||Piazza del Sale|wood|lib|#70452a|#f6e7c1
La Dispensa|La Dispensa|enoteca|Piazza del Sale|board|geo|#51602f|#f7efcf
Salt Tapas Bar|SALT|tapas bar|Piazza del Sale|neon|seb|#12222a|#9ff0e6
Andrea Manni|ANDREA MANNI|parrucchiere|Via dell'Unione|flat|bah|#c9c5bd|#1a1a1a
B.Rush|B.RUSH|parrucchieri|Via dell'Unione|box|rub|#fdfdfd|#7a2f8f
History Vintage Store|History|VINTAGE STORE|Via dell'Unione|board|cou|#d9c49a|#3a2a1a
Port Crouesty|PORT CROUESTY||Via dell'Unione|bands|bac|#1c3c5e|#f3f3ee
Fantasia Donna|Fantasia Donna|parrucchiera|Via dell'Unione|oval|scr|#c7a0cf|#3f1748
Bistrot degli Artisti|Bistrot degli Artisti||Via Garibaldi|flat|ink|#24405a|#f7d774
Las Palmas Express|LAS PALMAS|express|Via Garibaldi|box|com|#fff6d8|#e0621a
A Casa della Roby|A Casa della Roby|osteria mescita|Via Goldoni|board|pri|#e9d8b4|#6a2c1a
Al Posto Accanto|al Posto Accanto||Via Goldoni|flat|cor|#6f8a8a|#fffbe9
Boa Sorte Store|BOA SORTE|store|Via Goldoni|neon|tre|#172018|#ffd45e
Blanchard|BLANCHARD||Via Galilei|flat|lib|#ece8de|#27314a
L'Officina delle Fate|L’Officina delle Fate||Via Galilei|oval|gab|#cfe0d2|#4a2f6a
Macchi Abbigliamento|MACCHI|abbigliamento|Via Galilei|box|abk|#ffffff|#222a35
La Lunaria|La Lunaria|profumeria|Via Galilei|gold|sit|#2c2440|#dccfe8
B-Otto|B-OTTO||Via Galilei|neon|imp|#1b0f0f|#ff6a55
Matisse Stilisti|Matisse|stilisti|Strada Ginori|flat|mvb|#f0ece2|#1f5fa8
I Parrucchieri|i Parrucchieri||Strada Ginori|bands|ver|#d5dfe4|#7a1f2a
Antica Barberia|Antica Barberia||Via Aurelio Saffi|bands|alg|#f3eee2|#a3202a
Cosimi e Cabras|Cosimi e Cabras|parrucchieri|Via dei Lavatoi|board|bio|#2c3e35|#e9dfc2
Bar dei Lavatoi|Bar dei Lavatoi||Via dei Lavatoi|box|fra|#eef7fb|#1a5f8a
Al Cinghialino|Al Cinghialino|ristorante|Via del Mulino a Vento|wood|com|#7a4c2a|#ffe7b8
Grantosco|GRANTOSCO|ristorante|Via Solferino|relief|cam|#a89878|#4a1a16
Ristorante l'Angolino|l’Angolino|ristorante|Piazzetta Bruno Dominici|board|con|#e4d3a4|#2f4a2a
La Locanda dei Medici|La Locanda dei Medici||Piazza dei Martiri d'Istia|gold|tim|#4a1a20|#e6cd8c
Pizzeria Pappagone|Pappagone|pizzeria|Piazza Mensini|flat|sho|#c43a24|#fff2cc
Alma|ALMA|ristorante|Piazza dei Martiri d'Istia|flat|sel|#2a2624|#e9c9a0
Ottica Baldi|OTTICA BALDI||Via San Martino|box|ver|#f6f8fb|#c2281e
Miss B|Miss B||Via San Martino|flat|scr|#1c1c1f|#f3a9c4
Il Quadrifoglio|Il Quadrifoglio|erboristeria|Strada Ricasoli|board|can|#3f6e35|#f4f3d2
Boys and Girl|BOYS and GIRL||Via San Martino|bands|rub|#f2b632|#1c2a55
Ragazzi Italiani|Ragazzi Italiani||Corso Carducci|bands|tre|#f3f1ec|#1f6a3a
Babilonia|BABILONIA||Strada Ginori|board|jav|#6b2f4a|#f0cf9a
Libreria Paoline|Libreria Paoline||Piazza del Duomo|flat|bio|#b9c8d6|#1f2f55
Inferno +|INFERNO+|abbigliamento|Via Garibaldi|neon|abk|#160808|#ff5a3a
Ottica Guerreschi|Ottica Guerreschi||Corso Carducci|relief|geo|#d7dad6|#1f3f5a
Shock|SHOCK|abbigliamento|Via Manin|flat|imp|#e3d21f|#111111
Pizzeria Marchigiana|La Marchigiana|pizzeria|Via Manin|board|mvb|#a82a20|#fff0d0
Zenzero e Proposta|Zenzero e Proposta||Via Montebello|oval|cor|#d98a2b|#3a1c0c
Madamadorè|Madamadorè||Via Colombo|flat|gab|#e8c8c2|#7a2338
Angolo del Cucito|L’Angolo del Cucito||Via Manin|board|cou|#f1e9dc|#a5304a
Fiori in Piazza|Fiori in Piazza||Piazza San Michele|oval|ink|#3e7a4a|#fff5f0
Coppetelli Pellicce|COPPETELLI|pellicce|Via Montebello|gold|cam|#2f2119|#d9c08a
Rivintage|rivintage||Strada Paglialunga|bands|sho|#c96f3a|#fff3dc
Osteria del Mercato|Osteria del Mercato||Strada Vinzaglio|wood|geo|#3f5a48|#f4e6bb
Il Tagliapasta|il Tagliapasta|trattoria|Via Cavour|board|pri|#f3e9d0|#b0401f
Nero di Seppia|Nero di Seppia||Via Fanti|flat|sma|#16181c|#dfe6ea
Raccontincontri|Raccontincontri|libreria delle ragazze|Via Fanti|flat|can|#7b3f8c|#ffe9a8
arleKKino|arleKKino|gelateria artigianale|Viale Leonardo Ximenes|box|com|#fff5f7|#d02a7a
Maremma Tour|MAREMMA TOUR|viaggi|Corso Carducci|box|bah|#eef6fb|#0f5f9a
Istambul|ISTAMBUL|pizzeria kebab|Strada Ricasoli|box|imp|#fff2c0|#c21f1f
Essenza|Essenza|natural food|Viale Leonardo Ximenes|flat|con|#dbe5c5|#4a6a22
Crem Caffè|Crem Caffè|pasticceria|Viale Leonardo Ximenes|oval|sit|#6a3a22|#fbe3bd
Cinema nel Chiostro|CINEMA NEL CHIOSTRO||Piazza San Francesco|board|bac|#1f1f24|#f0c75e
Pizzeria da Nello|da Nello|pizzeria||flat|scr|#b8301f|#ffffff
Trattoria Il Giogo|Il Giogo|trattoria|Via Cesare Battisti|wood|sma|#5a3a22|#f3ddb0
Nicchi Frutta|NICCHI|frutta e verdura||board|sho|#2f7a35|#ffe45c
Delice Tea Room|Delice|TEA ROOM||oval|gab|#d8e6df|#3a5a55
Bar dei Mille|BAR DEI MILLE|||box|abk|#fffdf5|#1f4a8a
Sala Eden|SALA EDEN|||neon|sho|#120f24|#ff9ad0
Farmacia Mencarelli|Farmacia Mencarelli|||box|tre|#f5faf5|#15803c
La Spianatoia|La Spianatoia|||board|ink|#efe0bd|#5c3417
Cicli Mariotti|CICLI MARIOTTI|||bands|fra|#1c5fa0|#ffffff
Bar La Vasca|Bar La Vasca|||flat|mvb|#2f8f9a|#ffffff
Il Carrettino|Il Carrettino|||wood|com|#a5632f|#fff3d0
Arcimboldo|ARCIMBOLDO|||relief|jav|#c6b27a|#4a5a1f
Teatro Moderno|TEATRO MODERNO|||neon|bac|#1c0f12|#ffcf70
Computer Service|Computer Service|||box|cas|#f2f6fa|#2050a0
Yame Tea Poke|YAME|tea poke||flat|bah|#cfe3c0|#23402a
Bar Zero|BAR ZERO|||flat|luc|#26282c|#f2f2f2
Non Solo Grafica|Non Solo Grafica|||bands|rub|#f0f0f0|#d2307a
San Lorenzo|San Lorenzo|albergo||relief|pal|#d8caa8|#24456a
Pasticceria Corsi|Corsi|pasticceria panetteria||oval|lib|#8a4a2a|#fff0d2
Farmacia San Giuseppe|FARMACIA SAN GIUSEPPE|||box|ver|#f6faf6|#0f8a4a
Oasi del Benessere|Oasi del Benessere|||flat|cor|#a7cfc6|#1f4a4a
Quiosc|quiosc|||flat|seb|#f0b83a|#2a1a10
Lucchini|LUCCHINI|biancheria casa||flat|lib|#dfe3ec|#3a3f6a
Altro?|Altro?|gelateria caffetteria||box|sho|#fff7ea|#e0562a
Rigel|RIGEL|computer||neon|luc|#0e1a22|#8fe0ff
Patrizia Parrucchiera|Patrizia|parrucchiera||oval|scr|#e9b9c9|#6a1f3f
Bici Sport|BICI SPORT|||board|seb|#c9291f|#ffffff
Dip Chillout Cafè|DIP|chillout cafè||neon|rub|#14142a|#b79bff
Pizzeria Verace|Verace|pizzeria||board|gab|#24603a|#fff3d6
Tappeti Khouribech|Tappeti da Khouribech|||board|syl|#6a1a22|#ecc98a
Le Bontà|Le Bontà|gelateria||oval|com|#f7dfe6|#a0325a
Alfio|ALFIO|panificio||wood|geo|#b98a4a|#3a2010
Bar Allegro|Bar Allegro|||flat|ink|#f3cf3f|#1f3f7a
Yellow|YELLOW|||flat|abk|#f7d417|#151515
Luna Rossa|Luna Rossa|||flat|pal|#1a1c2a|#e2574a
Coffee Time|COFFEE TIME|||bands|cou|#4a3024|#f3e2c4
Bar Cristall|Bar Cristall|||neon|sit|#13202c|#bfeaff
Trattoria 2000|TRATTORIA 2000|||box|fra|#fff8ea|#8a1f1f
Pizzeria Blitz|BLITZ|ristorante pizzeria||neon|imp|#141414|#ffe14a
Bluemooncafè|bluemooncafè|||neon|can|#0f1838|#8fb4ff
Bar Vecchia Guardia|Vecchia Guardia|bar||board|alg|#5a1f1f|#f0dca6
Diacciati|DIACCIATI|riparazione calzature||board|cou|#5b4632|#f6e7c6
Fabbrica Dei Gusti|Fabbrica dei Gusti|||flat|bac|#8f9a3a|#ffffff
Bike Center|BIKE CENTER|||box|bac|#f4f4f4|#e0481c
Bar Italico|BAR ITALICO|||relief|bac|#d8d2c4|#233a2e
Caffè dei fiori|Caffè dei Fiori|||oval|pal|#f3e4ea|#8a3a5a
Isle of Skye|Isle of Skye|pub||wood|sma|#1f3350|#e6d3a0
Pizzeria da Andrea|da Andrea|pizzeria||board|mvb|#f7ecd0|#b5281c
Non Solo Pizza|NON SOLO PIZZA|||box|seb|#fff6e0|#c4301e
Panificio Baccinello|Baccinello|panificio pasticceria||wood|con|#d2ab6c|#4a2510
Panificio '900|Panificio ’900|||bands|lib|#efe2c2|#7a3a1c
Prodotti La Contessa|La Contessa|prodotti tipici||gold|gab|#33402a|#e4d08c
La Perla Nera|La Perla Nera|||flat|sma|#0f1216|#cfd6de
Il Fontanile|Il Fontanile|||relief|con|#bfc9b8|#2f4f6a
Bar Atlantic|ATLANTIC|bar||bands|tre|#1d4f8a|#ffffff
BarbaBook|BarbaBook|cartolibreria||flat|sho|#2f7f78|#fff4c8
Pasticceria Siciliana|Pasticceria Siciliana|||oval|scr|#f6e7b5|#b0421f
On The Road Cafè|ON THE ROAD|cafè||board|bac|#2b2b2b|#f2a33a
Pantera Rosa|Pantera Rosa|||neon|ink|#24101c|#ff8ac0
Asphalt Ink|ASPHALT INK|tattoo||flat|alg|#1b1b1d|#d8d8d8
L'Igloo|L’IGLOO|gelateria||box|mvb|#eefaff|#2a8fc8
Casa Fiorini|Casa Fiorini|formaggi||board|pal|#f3e3a4|#5a3a14
Cartolinea|cartolinea|||box|can|#ffffff|#d1442a
Bar Mario|BAR MARIO|||board|ver|#2a5a3a|#fff6d8
Porca Vacca|PORCA VACCA|||wood|sho|#8a2f22|#ffeccb
`.trim().split('\n').map(line => { const [name, text, small, street, look, font, back, ink] = line.split('|'); return { name, text, small, street, look, font, back, ink }; });
if (typeof module !== 'undefined') module.exports = SIGNS;
