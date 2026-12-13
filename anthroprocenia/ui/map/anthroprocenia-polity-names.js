import { REALISTIC_AGES } from './anthroprocenia-calendar.js';

// Dated homeland roots: historical realms/cultures and prehistoric local proxies, ordered [startYear, root, adjective]
// (negative years are BCE). An entry lasts until the next one begins; the first also covers every earlier year and the
// last continues indefinitely. A root is the bare country name and never carries a government title. Where root and
// adjective are the same word the name does not inflect ("the Shang", not "the Shangs"). OWN marks the people's own
// age, in which its dynastic, league and other protected forms and its traditional alternate names apply.
// Prehistoric languages and endonyms are usually unknown. Site names and later local geographic/cultural names
// below are naming proxies, not attestations of prehistoric states, self-names, or linguistic continuity.
const OWN = true;
const own = (timeline, ...roots) => timeline.map(entry => roots.includes(entry[1]) ? [entry[0], entry[1], entry[2], OWN] : entry);
const until = (timeline, year) => timeline.filter(entry => entry[0] < year);

const CHINA = [
  [-2070, 'Xia', 'Xia'], [-1600, 'Shang', 'Shang'], [-1046, 'Zhou', 'Zhou'], [-221, 'Qin', 'Qin'], [-202, 'Han', 'Han'],
  [220, 'Wei', 'Wei'], [266, 'Jin', 'Jin'], [439, 'Bei Wei', 'Tuoba'], [581, 'Sui', 'Sui'], [618, 'Tang', 'Tang'],
  [907, 'Wudai', 'Wudai'], [960, 'Song', 'Song'], [1271, 'Yuan', 'Yuan'], [1368, 'Ming', 'Ming'], [1644, 'Qing', 'Qing'],
  [1912, 'China', 'Chinese'],
];
const JAPAN = [
  [-4000, 'Jomon', 'Jomon'], [-900, 'Yayoi', 'Yayoi'], [250, 'Yamato', 'Yamato'], [710, 'Nara', 'Nara'],
  [794, 'Heian-kyo', 'Heian'], [1185, 'Kamakura', 'Kamakura'], [1336, 'Muromachi', 'Ashikaga'],
  [1467, 'Sengoku', 'Sengoku'], [1573, 'Azuchi', 'Azuchi'], [1603, 'Edo', 'Tokugawa'], [1868, 'Nihon', 'Japanese'],
];
const KOREA = [
  [-4000, 'Jeulmun', 'Jeulmun'], [-1500, 'Mumun', 'Mumun'], [-300, 'Jin-guk', 'Jin'], [-108, 'Jinhan', 'Jinhan'],
  [356, 'Silla', 'Silla'], [935, 'Goryeo', 'Goryeo'], [1392, 'Joseon', 'Joseon'], [1897, 'Daehan', 'Korean'],
  [1948, 'Hanguk', 'Korean'],
];
const HAN_RIVER = [
  [-4000, 'Jeulmun', 'Jeulmun'], [-1500, 'Mumun', 'Mumun'], [-300, 'Jin-guk', 'Jin'], [-108, 'Mahan', 'Mahan'],
  [-18, 'Baekje', 'Baekje'], [475, 'Goguryeo', 'Goguryeo'], [553, 'Silla', 'Silla'], [901, 'Taebong', 'Taebong'],
  [918, 'Goryeo', 'Goryeo'], [1392, 'Joseon', 'Joseon'], [1897, 'Daehan', 'Korean'], [1948, 'Hanguk', 'Korean'],
];
const BRANDENBURG = [
  [-4300, 'Baalberge', 'Baalberge'], [-3100, 'Kujawy', 'Kujawy'],
  [-2800, 'Saale', 'Saale'], [-2300, 'Unetice', 'Unetice'], [-1600, 'Havel', 'Havel'],
  [-1300, 'Lusatia', 'Lusatian'], [-600, 'Jastorf', 'Jastorf'], [-58, 'Suebia', 'Suebian'], [600, 'Hevelli', 'Hevellian'],
  [1157, 'Brandenburg', 'Brandenburgian'], [1701, 'Preussen', 'Prussian'], [1871, 'Germany', 'German'],
];
const EGYPT = [
  [-4000, 'Naqada', 'Naqadan'], [-3100, 'Thinis', 'Thinite'], [-2686, 'Memphis', 'Memphite'],
  [-2160, 'Herakleopolis', 'Herakleopolitan'], [-2055, 'Thebes', 'Theban'], [-1650, 'Avaris', 'Hyksos'],
  [-1550, 'Kemet', 'Kemetic'], [-1069, 'Tanis', 'Tanite'], [-747, 'Kush', 'Kushite'], [-664, 'Sais', 'Saite'],
  [-525, 'Mudraya', 'Mudrayan'], [-332, 'Aigyptos', 'Ptolemaic'], [-30, 'Aegyptus', 'Aegyptian'], [641, 'Misr', 'Misri'],
  [969, 'Fatimids', 'Fatimid'], [1171, 'Ayyubids', 'Ayyubid'], [1250, 'Mamluks', 'Mamluk'], [1517, 'Egypt', 'Egyptian'],
];
const PERSIA = [
  [-2700, 'Elam', 'Elamite'], [-650, 'Anshan', 'Anshanite'], [-550, 'Persia', 'Achaemenid'], [-330, 'Persis', 'Persian'],
  [224, 'Eranshahr', 'Sasanian'], [651, 'Fars', 'Farsi'], [934, 'Buyids', 'Buyid'], [1062, 'Seljuks', 'Seljuk'],
  [1148, 'Salghurids', 'Salghurid'], [1256, 'Ilkhanids', 'Ilkhanid'], [1335, 'Muzaffarids', 'Muzaffarid'],
  [1393, 'Timurids', 'Timurid'], [1452, 'Aq Qoyunlu', 'Turkoman'], [1501, 'Safavids', 'Safavid'],
  [1736, 'Afsharids', 'Afsharid'], [1751, 'Zand', 'Zand'], [1794, 'Qajars', 'Qajar'], [1925, 'Iran', 'Iranian'],
];
const MESOPOTAMIA = [
  [-4000, 'Uruk', 'Urukean'], [-3100, 'Sumer', 'Sumerian'], [-2334, 'Akkad', 'Akkadian'], [-2154, 'Gutium', 'Gutian'],
  [-2112, 'Ur', 'Ur'], [-2004, 'Isin', 'Isin'], [-1894, 'Babil', 'Babylonian'], [-1595, 'Karduniash', 'Kassite'],
  [-1155, 'Babylonia', 'Babylonian'], [-626, 'Chaldea', 'Chaldean'], [-539, 'Babirush', 'Babirushian'],
  [-312, 'Seleucids', 'Seleucid'], [-141, 'Parthia', 'Parthian'], [224, 'Asoristan', 'Sasanian'], [637, 'Iraq', 'Iraqi'],
  [750, 'Abbasids', 'Abbasid'], [1258, 'Ilkhanids', 'Ilkhanid'], [1335, 'Jalayirids', 'Jalayirid'],
  [1410, 'Qara Qoyunlu', 'Turkoman'], [1508, 'Safavids', 'Safavid'], [1534, 'Baghdad', 'Baghdadi'], [1920, 'Iraq', 'Iraqi'],
];
const LATIUM = [
  [-3600, 'Rinaldone', 'Rinaldone'], [-2200, 'Appennini', 'Appennini'], [-1200, 'Latium', 'Latin'], [-753, 'Roma', 'Roman'],
  [476, 'Italia', 'Italic'], [554, 'Ravenna', 'Ravennate'], [756, 'Papacy', 'Papal'], [1870, 'Italy', 'Italian'],
];
const GAUL = [
  [-4000, 'Chassey', 'Chasseen'], [-3100, 'Seine-Oise-Marne', 'Seine-Oise-Marne'], [-2500, 'Artenac', 'Artenac'],
  [-1600, 'Hagenau', 'Hagenau'], [-1300, 'Rhenus', 'Rhenish'], [-800, 'Hallstatt', 'Hallstatt'],
  [-450, 'Gauls', 'Gallic'], [-50, 'Gallia', 'Gallo-Roman'], [486, 'Francia', 'Frankish'], [987, 'France', 'French'],
];
const BRITAIN = [
  [-4000, 'Hafren', 'Hafren'], [-2500, 'Prydain', 'Brythonic'], [-2000, 'Dumnonia', 'Dumnonian'],
  [-1400, 'Durotriges', 'Durotrigian'], [-800, 'Pritani', 'Brittonic'], [43, 'Britannia', 'Britannic'],
  [410, 'Prydain', 'Brythonic'], [577, 'Angelcynn', 'Anglo-Saxon'], [927, 'England', 'English'],
  [1707, 'Great Britain', 'British'],
];
const SCOTLAND = [
  [-3600, 'Arcaibh', 'Arcaibh'], [-3100, 'Arcaibh', 'Arcaibh'], [-2500, 'Druim Alban', 'Alban'],
  [-800, 'Caledonia', 'Caledonian'], [297, 'Pictland', 'Pictish'], [843, 'Alba', 'Alban'], [1286, 'Scotland', 'Scottish'],
];
const IRELAND = [
  [-3800, 'Boinn', 'Boinn'], [-2500, 'Boinn', 'Boinn'], [-1200, 'Uibh Fhaili', 'Uibh Fhaili'], [-500, 'Iverni', 'Ivernian'],
  [100, 'Eriu', 'Gaelic'], [795, 'Eire', 'Irish'], [1171, 'Ireland', 'Irish'],
];
const JAVA = [
  [-4000, 'Sampung', 'Sampung'], [-1500, 'Kendenglembu', 'Kendenglembu'], [-400, 'Buni', 'Buni'], [358, 'Taruma', 'Taruma'],
  [669, 'Kalingga', 'Kalingga'],
  [732, 'Medang', 'Medang'], [1019, 'Kahuripan', 'Kahuripan'], [1045, 'Kediri', 'Kediri'],
  [1222, 'Singhasari', 'Singhasari'], [1293, 'Majapahit', 'Majapahit'], [1527, 'Demak', 'Demak'],
  [1587, 'Mataram', 'Mataram'], [1755, 'Yogyakarta', 'Javanese'], [1830, 'East Indies', 'East Indian'],
  [1945, 'Indonesia', 'Indonesian'],
];
const BASIN_OF_MEXICO = [
  [-4000, 'Tlapacoya', 'Tlapacoya'], [-1250, 'Tlatilco', 'Tlatilco'], [-800, 'Cuicuilco', 'Cuicuilco'],
  [-100, 'Teotihuacan', 'Teotihuacano'], [650, 'Coyotlatelco', 'Coyotlatelco'], [900, 'Tollan', 'Toltec'],
  [1150, 'Culhuacan', 'Culhua'], [1371, 'Azcapotzalco', 'Tepanec'], [1428, 'Mexica', 'Mexica'],
  [1521, 'Nueva Espana', 'Novohispanic'], [1821, 'Mexico', 'Mexican'],
];
const CHAO_PHRAYA = [
  [-4000, 'Hoabinh', 'Hoabinhian'], [-2000, 'Ban Kao', 'Ban Kao'], [-500, 'Ban Don Ta Phet', 'Ban Don Ta Phet'],
  [100, 'Suvarnabhumi', 'Suvarnabhumi'], [550, 'Dvaravati', 'Dvaravati'], [1000, 'Lavo', 'Lavo'],
  [1351, 'Ayutthaya', 'Ayutthayan'], [1767, 'Thonburi', 'Thonburi'], [1782, 'Siam', 'Siamese'], [1939, 'Thailand', 'Thai'],
];
const HISPANIOLA = [
  [-4000, 'Casimira', 'Casimiroid'], [600, 'Ostiones', 'Ostionoid'], [1200, 'Taino', 'Taino'],
  [1493, 'Hispaniola', 'Hispaniolan'],
];
const SOUTHWEST = [
  [-5500, 'Oshara', 'Oshara'], [-1000, 'Hisatsinom', 'Hisatsinom'], [750, 'Pueblo', 'Pueblo'],
];
const DNIEPER = [
  [-4800, 'Trypillia', 'Trypillian'], [-3300, 'Yamnaya', 'Yamnaya'], [-2800, 'Dnipro', 'Dnipro'],
  [-1900, 'Trzciniec', 'Trzciniec'], [-1200, 'Chornolis', 'Chornolis'], [-700, 'Scythia', 'Scythian'],
  [-200, 'Zarubintsy', 'Zarubintsy'], [200, 'Chernyakhov', 'Chernyakhov'], [450, 'Antes', 'Antean'],
  [650, 'Polans', 'Polanian'], [882, 'Rus', 'Rus'], [1240, 'Jochi', 'Jochid'], [1362, 'Lithuania', 'Lithuanian'],
  [1569, 'Rzeczpospolita', 'Polish'], [1648, 'Zaporozhzhia', 'Cossack'], [1764, 'Little Russia', 'Little Russian'],
  [1917, 'Ukraine', 'Ukrainian'],
];
const STEPPE_MONGOLIA = [
  [-3300, 'Afanasievo', 'Afanasievo'], [-2500, 'Chemurchek', 'Chemurchek'], [-1400, 'Khangai', 'Khangai'],
  [-700, 'Khentii', 'Khentii'], [-209, 'Xiongnu', 'Xiongnu'], [93, 'Xianbei', 'Xianbei'], [330, 'Rouran', 'Rouran'],
  [552, 'GoTurks', 'Gokturk'], [744, 'Uyghurs', 'Uyghur'], [840, 'Kyrgyz', 'Kyrgyz'], [924, 'Liao', 'Khitan'],
  [1125, 'Khamag Mongol', 'Khamag'], [1206, 'Mongol Uls', 'Mongol'], [1368, 'Beiyuan', 'Yuan'],
  [1635, 'Khalkha', 'Khalkha'], [1911, 'Mongolia', 'Mongolian'],
];

export const CIV_POLITY_TIMELINES = {
  // East Asia
  HAN: own(CHINA, 'Han'),
  MING: own(CHINA, 'Ming'),
  QING: own(CHINA, 'Qing'),
  HEIAN: own(JAPAN, 'Heian-kyo'),
  SENGOKU: own(JAPAN, 'Sengoku', 'Azuchi'),
  MEIJI: own(JAPAN, 'Nihon'),
  SILLA: own(KOREA, 'Silla'),
  GORYEO: own(HAN_RIVER, 'Goryeo'),
  JOSEON: own(HAN_RIVER, 'Joseon'),
  MONGOLIA: own(STEPPE_MONGOLIA, 'Mongol Uls'),
  XIONGNU: own(STEPPE_MONGOLIA, 'GoTurks'),
  DAIVIET: [
    [-4000, 'Da But', 'Da But'], [-2000, 'Phung Nguyen', 'Phung Nguyen'], [-1500, 'Dong Dau', 'Dong Dau'],
    [-1100, 'Go Mun', 'Go Mun'], [-700, 'Van Lang', 'Lac Viet'], [-257, 'Au Lac', 'Au Lac'], [-207, 'Nanyue', 'Nanyue'],
    [-111, 'Jiaozhi', 'Jiaozhi'], [544, 'Van Xuan', 'Van Xuan'], [602, 'Annan', 'Annamese'], [939, 'Dai Co Viet', 'Viet'],
    [1054, 'Dai Viet', 'Viet', OWN], [1804, 'Dai Nam', 'Dai Nam'], [1887, 'Tonkin', 'Tonkinese'],
    [1945, 'Vietnam', 'Vietnamese'],
  ],
  // Southeast Asia and Oceania
  KHMER: [
    [-3400, 'Samrong Sen', 'Samrong Sen'], [68, 'Funan', 'Funanese'], [550, 'Chenla', 'Chenla'],
    [802, 'Kambuja', 'Khmer', OWN], [1431, 'Cambodia', 'Cambodian'],
  ],
  AYUTTHAYA: own(CHAO_PHRAYA, 'Ayutthaya'),
  SIAM: own(CHAO_PHRAYA, 'Siam'),
  JAVANESE: JAVA,
  MAJAPAHIT: own(JAVA, 'Majapahit'),
  INDONESIA: own(JAVA, 'Indonesia'),
  HAWAII: [[-1500, 'Lapita', 'Lapita'], [-500, 'Hawaiki', 'Hawaiki'], [1000, 'Hawaii', 'Hawaiian', OWN]],
  TAHITI: [[-1500, 'Lapita', 'Lapita'], [-500, 'Hawaiki', 'Hawaiki'], [1000, 'Tahiti', 'Tahitian', OWN]],
  TONGA: [[-900, 'Lapita', 'Lapita'], [-500, 'Tongatapu', 'Tongatapu'], [950, 'Tonga', 'Tongan', OWN]],
  // South Asia
  MAURYA: [
    [-2500, 'Chirand', 'Chirand'], [-1500, 'Kikata', 'Kikata'], [-700, 'Magadha', 'Magadhan'],
    [-322, 'Maurya', 'Mauryan', OWN], [-185, 'Shunga', 'Shunga'], [-73, 'Kanva', 'Kanva'],
    [-28, 'Pataliputra', 'Pataliputran'], [319, 'Gupta', 'Gupta'], [550, 'Magadha', 'Magadhan'], [750, 'Pala', 'Pala'],
    [1161, 'Sena', 'Sena'], [1203, 'Delhi', 'Delhi'], [1526, 'Hindustan', 'Mughal'], [1765, 'Bengal', 'Bengali'],
    [1858, 'India', 'Indian'],
  ],
  MUGHAL: [
    [-3300, 'Harappa', 'Harappan'], [-1500, 'Bharata', 'Bharata'], [-1200, 'Kuru', 'Kuru'], [-345, 'Nanda', 'Nanda'],
    [-322, 'Maurya', 'Mauryan'], [-185, 'Shunga', 'Shunga'], [60, 'Kushan', 'Kushan'], [240, 'Yaudheya', 'Yaudheya'],
    [345, 'Gupta', 'Gupta'], [550, 'Thanesar', 'Vardhana'], [606, 'Kannauj', 'Kannauji'], [1018, 'Tomara', 'Tomara'],
    [1152, 'Chauhan', 'Chauhan'], [1206, 'Delhi', 'Delhi'], [1526, 'Hindustan', 'Mughal', OWN], [1858, 'India', 'Indian'],
  ],
  CHOLA: [
    [-1200, 'Tamilakam', 'Tamil'], [-300, 'Cola', 'Chola'], [300, 'Kalabhra', 'Kalabhra'], [575, 'Pallava', 'Pallava'],
    [848, 'Cola', 'Chola', OWN], [1279, 'Pandya', 'Pandya'], [1335, 'Mabar', 'Mabar'],
    [1378, 'Vijayanagara', 'Vijayanagara'], [1532, 'Thanjavur', 'Thanjavur'], [1799, 'Madras', 'Madras'],
    [1947, 'India', 'Indian'],
  ],
  NEPAL: [
    [-4000, 'Kirata', 'Kirata'], [400, 'Licchavi', 'Licchavi'], [879, 'Thakuri', 'Thakuri'], [1201, 'Malla', 'Malla'],
    [1482, 'Kantipur', 'Newar'], [1768, 'Gorkha', 'Gorkhali'], [1846, 'Nepal', 'Nepali', OWN],
  ],
  AFGHANISTAN: [
    [-4000, 'Mundigak', 'Mundigak'], [-2300, 'Oxus', 'Oxus'], [-1500, 'Kamboja', 'Kamboja'],
    [-550, 'Arachosia', 'Arachosian'], [-305, 'Maurya', 'Mauryan'], [-180, 'Yavana', 'Indo-Greek'], [30, 'Kushan', 'Kushan'],
    [230, 'Kushanshahr', 'Kushano-Sasanian'], [390, 'Kidarites', 'Kidarite'], [480, 'Hephthalites', 'Hephthalite'],
    [565, 'Kabulistan', 'Kabul Shahi'], [870, 'Saffarids', 'Saffarid'], [977, 'Ghaznavids', 'Ghaznavid'],
    [1186, 'Ghurids', 'Ghurid'], [1221, 'Chagatai', 'Chagatai'], [1370, 'Timurids', 'Timurid'],
    [1504, 'Kabul', 'Mughal'], [1747, 'Afghanistan', 'Afghan', OWN],
  ],
  // Central Asia and the steppe
  SCYTHIA: [
    [-4500, 'Serednii Stih', 'Serednii Stih'], [-3300, 'Yamnaya', 'Yamnaya'], [-2600, 'Don', 'Don'],
    [-2000, 'Srubnaya', 'Srubnaya'], [-1200, 'Cimmeria', 'Cimmerian'], [-700, 'Scythia', 'Scythian', OWN],
    [-200, 'Sarmatia', 'Sarmatian'], [250, 'Oium', 'Gothic'], [375, 'Huns', 'Hunnic'], [469, 'Kutrigurs', 'Kutrigur'],
    [632, 'Onoguria', 'Bulgar'], [668, 'Khazaria', 'Khazar'], [900, 'Pechenegs', 'Pecheneg'],
    [1060, 'Cumania', 'Cuman'], [1240, 'Jochi', 'Jochid'], [1449, 'Crimea', 'Crimean'],
    [1783, 'New Russia', 'New Russian'], [1917, 'Ukraine', 'Ukrainian'],
  ],
  KHWARAZMIANS: [
    [-4000, 'Kelteminar', 'Kelteminar'], [-2000, 'Suyargan', 'Suyargan'], [-1500, 'Tazabagyab', 'Tazabagyab'],
    [-1000, 'Amirabad', 'Amirabad'], [-600, 'Chorasmia', 'Chorasmian'], [305, 'Afrighids', 'Afrighid'],
    [995, 'Mamunids', 'Mamunid'], [1017, 'Ghaznavids', 'Ghaznavid'], [1041, 'Seljuks', 'Seljuk'],
    [1077, 'Khwarazm', 'Khwarazmian', OWN], [1231, 'Jochi', 'Jochid'], [1360, 'Sufids', 'Sufid'],
    [1388, 'Timurids', 'Timurid'], [1511, 'Khiva', 'Khivan'], [1924, 'Uzbekistan', 'Uzbek'],
  ],
  TIMURIDS: [
    [-4000, 'Sarazm', 'Sarazm'], [-2000, 'Oxus', 'Oxus'], [-1500, 'Andronovo', 'Andronovo'], [-800, 'Sogdia', 'Sogdian'],
    [-329, 'Maracanda', 'Macedonian'], [-250, 'Bactria', 'Greco-Bactrian'], [-130, 'Kangju', 'Kangju'],
    [260, 'Sogdia', 'Sogdian'], [560, 'GoTurks', 'Gokturk'], [658, 'Sughd', 'Sogdian'], [750, 'Mawarannahr', 'Transoxianan'],
    [819, 'Samanids', 'Samanid'], [999, 'Karakhanids', 'Karakhanid'], [1212, 'Khwarazm', 'Khwarazmian'],
    [1220, 'Chagatai', 'Chagatai'], [1370, 'Timurids', 'Timurid', OWN], [1500, 'Bukhara', 'Bukharan'],
    [1868, 'Turkestan', 'Turkestani'], [1924, 'Uzbekistan', 'Uzbek'],
  ],
  KAZAKH: [
    [-3700, 'Botai', 'Botai'], [-2000, 'Andronovo', 'Andronovo'], [-1300, 'Begazy-Dandybai', 'Begazy'],
    [-800, 'Saka', 'Saka'], [-200, 'Kangju', 'Kangju'], [450, 'Hephthalites', 'Hephthalite'], [552, 'GoTurks', 'Gokturk'],
    [766, 'Oghuz Yabgu', 'Oghuz'], [1055, 'Kipchaks', 'Kipchak'], [1227, 'Jochi', 'Jochid'],
    [1428, 'Uzbek Ulus', 'Uzbek'], [1465, 'Kazakhs', 'Kazakh', OWN], [1847, 'Steppe Krai', 'Steppe'],
    [1920, 'Kazakhstan', 'Kazakh'],
  ],
  // Near East and North Africa
  EGYPT: own(EGYPT, 'Memphis', 'Thebes', 'Kemet'),
  WAFDISTEGYPT: own(EGYPT, 'Egypt'),
  PERSIA: own(PERSIA, 'Persia'),
  QAJAR: own(PERSIA, 'Qajars'),
  BABYLON: own(MESOPOTAMIA, 'Babil'),
  ABBASID: own(MESOPOTAMIA, 'Abbasids'),
  ASSYRIA: [
    [-4000, 'Gawra', 'Gawran'], [-3000, 'Nineveh', 'Ninevite'], [-2334, 'Akkad', 'Akkadian'],
    [-2025, 'Ashshur', 'Assyrian', OWN], [-609, 'Chaldea', 'Chaldean'], [-539, 'Athura', 'Athuran'],
    [-312, 'Seleucids', 'Seleucid'], [-141, 'Adiabene', 'Adiabenian'], [637, 'Jazira', 'Jaziran'],
    [905, 'Hamdanids', 'Hamdanid'], [990, 'Uqaylids', 'Uqaylid'], [1096, 'Seljuks', 'Seljuk'], [1127, 'Zengids', 'Zengid'],
    [1258, 'Ilkhanids', 'Ilkhanid'], [1335, 'Jalayirids', 'Jalayirid'], [1410, 'Qara Qoyunlu', 'Turkoman'],
    [1534, 'Mosul', 'Mosuli'], [1920, 'Iraq', 'Iraqi'],
  ],
  TYRE: [
    [-4400, 'Ghassul', 'Ghassulian'], [-3500, 'Canaan', 'Canaanite'], [-1200, 'Tyre', 'Tyrian', OWN],
    [-539, 'Phoenicia', 'Phoenician'], [636, 'Sham', 'Shami'], [1124, 'Outremer', 'Frankish'], [1291, 'Mamluks', 'Mamluk'],
    [1516, 'Sidon', 'Sidonian'], [1920, 'Lebanon', 'Lebanese'],
  ],
  CARTHAGE: [
    [-4000, 'Gafsa', 'Gafsa'], [-2700, 'Libya', 'Libyan'], [-814, 'Qart Hadasht', 'Punic', OWN],
    [-146, 'Africa', 'African'], [439, 'Vandals', 'Vandal'], [534, 'Carthago', 'Carthaginian'],
    [698, 'Ifriqiya', 'Ifriqiyan'], [800, 'Aghlabids', 'Aghlabid'], [909, 'Fatimids', 'Fatimid'], [972, 'Zirids', 'Zirid'],
    [1159, 'Almohads', 'Almohad'], [1229, 'Hafsids', 'Hafsid'], [1574, 'Tunis', 'Tunisian'], [1956, 'Tunisia', 'Tunisian'],
  ],
  ALMOHADS: [
    [-4000, 'Gafsa', 'Gafsa'], [-1200, 'Gaetulia', 'Gaetulian'], [-300, 'Mauretania', 'Mauretanian'],
    [708, 'Maghreb', 'Maghrebi'], [744, 'Barghawata', 'Barghawata'], [1060, 'Almoravids', 'Almoravid'],
    [1147, 'Almohads', 'Almohad', OWN], [1269, 'Marinids', 'Marinid'], [1472, 'Wattasids', 'Wattasid'],
    [1554, 'Saadians', 'Saadian'], [1666, 'Morocco', 'Moroccan'],
  ],
  BERBER: [
    [-4000, 'Gafsa', 'Gafsa'], [-1200, 'Gaetulia', 'Gaetulian'], [-300, 'Mauretania', 'Mauretanian'],
    [708, 'Maghreb', 'Maghrebi'], [744, 'Barghawata', 'Barghawata'], [1060, 'Almoravids', 'Almoravid'],
    [1147, 'Almohads', 'Almohad'], [1269, 'Marinids', 'Marinid'], [1472, 'Wattasids', 'Wattasid'],
    [1554, 'Saadians', 'Saadian'], [1613, 'Tazerwalt', 'Amazigh', OWN], [1882, 'Morocco', 'Moroccan'],
  ],
  OTTOMANS: [
    [-4800, 'Kumtepe', 'Kumtepe'], [-3000, 'Troy', 'Trojan'], [-1180, 'Phrygia', 'Phrygian'], [-700, 'Bithynia', 'Bithynian'],
    [395, 'Byzantium', 'Byzantine'], [1299, 'Osmanli', 'Ottoman', OWN], [1923, 'Turkiye', 'Turkish'],
  ],
  SELJUK: [
    [-5700, 'Canhasan', 'Canhasan'], [-2300, 'Purushanda', 'Purushandan'], [-1650, 'Hatti', 'Hittite'],
    [-1180, 'Tabal', 'Tabalian'], [-713, 'Phrygia', 'Phrygian'], [-680, 'Lydia', 'Lydian'],
    [-546, 'Katpatuka', 'Cappadocian'], [-333, 'Lycaonia', 'Lycaonian'], [395, 'Byzantium', 'Byzantine'],
    [1077, 'Rum', 'Seljuk', OWN], [1308, 'Karaman', 'Karamanid'], [1487, 'Osmanli', 'Ottoman'], [1923, 'Turkiye', 'Turkish'],
  ],
  BYZANTIUM: [
    [-1200, 'Thrace', 'Thracian'], [-667, 'Byzantion', 'Byzantian'], [330, 'Byzantium', 'Byzantine', OWN],
    [1204, 'Romania', 'Latin'], [1261, 'Rhomania', 'Rhomaic', OWN], [1453, 'Osmanli', 'Ottoman'],
    [1923, 'Turkiye', 'Turkish'],
  ],
  // Sub-Saharan Africa
  AKSUM: [
    [-2500, 'Punt', 'Puntite'], [-980, 'Dmt', 'Dmt'], [-400, 'Habashat', 'Habesha'], [50, 'Aksum', 'Aksumite', OWN],
    [960, 'Zagwe', 'Zagwe'], [1270, 'Abyssinia', 'Abyssinian'], [1769, 'Tigray', 'Tigrayan'], [1855, 'Ethiopia', 'Ethiopian'],
  ],
  SONGHAI: [
    [-5200, 'Tenere', 'Tenerean'], [-2500, 'Tilemsi', 'Tilemsi'], [600, 'Kawkaw', 'Kawkaw'], [1325, 'Mali', 'Malian'],
    [1430, 'Songhay', 'Songhay', OWN], [1591, 'Arma', 'Arma'], [1787, 'Iwellemmedan', 'Tuareg'],
    [1899, 'Soudan', 'Soudanese'], [1960, 'Mali', 'Malian'],
  ],
  WAGADU: [
    [-2200, 'Tichitt', 'Tichitt'], [300, 'Wagadu', 'Soninke', OWN], [1203, 'Sosso', 'Sosso'], [1235, 'Mali', 'Malian'],
    [1450, 'Diarra', 'Diarra'], [1754, 'Kaarta', 'Bambara'], [1854, 'Toucouleur', 'Toucouleur'],
    [1890, 'Soudan', 'Soudanese'], [1960, 'Mauritania', 'Mauritanian'],
  ],
  ASHANTI: [
    [-2100, 'Kintampo', 'Kintampo'], [1000, 'Bono', 'Bono'], [1450, 'Adansi', 'Adansi'], [1620, 'Denkyira', 'Denkyira'],
    [1701, 'Asanteman', 'Asante', OWN], [1902, 'Gold Coast', 'Gold Coast'], [1957, 'Ghana', 'Ghanaian'],
  ],
  BUGANDA: [
    [-4000, 'Kansyore', 'Kansyore'], [-500, 'Urewe', 'Urewe'], [1000, 'Kitara', 'Kitara'], [1300, 'Buganda', 'Ganda', OWN],
    [1894, 'Uganda', 'Ugandan'],
  ],
  ZIMBABWE: [
    [-4000, 'Matobo', 'Matobo'], [200, 'Gokomere', 'Gokomere'], [700, 'Zhizo', 'Zhizo'],
    [1075, 'Mapungubwe', 'Mapungubwean'], [1220, 'Zimbabwe', 'Zimbabwean', OWN], [1450, 'Butua', 'Torwa'],
    [1683, 'Rozvi', 'Rozvi'], [1838, 'Mthwakazi', 'Ndebele'], [1890, 'Rhodesia', 'Rhodesian'],
    [1980, 'Zimbabwe', 'Zimbabwean'],
  ],
  MADAGASCAR: [
    [-4000, 'Barito', 'Barito'], [500, 'Vazimba', 'Vazimba'], [1000, 'Antalaotra', 'Antalaotra', OWN],
    [1540, 'Imerina', 'Merina'], [1817, 'Madagascar', 'Malagasy'],
  ],
  // Mediterranean Europe
  GREECE: [
    [-1750, 'Mycenae', 'Mycenaean'], [-1100, 'Hellenes', 'Hellenic', OWN], [-480, 'Hellas', 'Hellenic', OWN],
    [-338, 'Macedon', 'Macedonian'], [-146, 'Achaea', 'Achaean'], [395, 'Byzantium', 'Byzantine'],
    [1204, 'Morea', 'Moreot'], [1460, 'Rumelia', 'Rumelian'], [1821, 'Greece', 'Greek'],
  ],
  ROME: own(LATIUM, 'Roma'),
  PAPALSTATES: own(LATIUM, 'Papacy'),
  VATICAN: [...LATIUM, [1929, 'Vatican', 'Vatican', OWN]],
  FLORENCE: [
    [-3600, 'Rinaldone', 'Rinaldone'], [-2200, 'Appennini', 'Appennini'], [-1150, 'Villanova', 'Villanovan'],
    [-720, 'Etruria', 'Etruscan'], [-264, 'Roma', 'Roman'], [476, 'Italia', 'Italic'], [568, 'Tuscia', 'Tuscian'],
    [1115, 'Florence', 'Florentine', OWN], [1532, 'Tuscany', 'Tuscan'], [1861, 'Italy', 'Italian'],
  ],
  LOMBARDS: [
    [-3800, 'Lagozza', 'Lagozza'], [-3400, 'Remedello', 'Remedello'], [-2200, 'Polada', 'Polada'],
    [-1650, 'Terramare', 'Terramare'], [-1150, 'Golasecca', 'Golasecca'], [-400, 'Insubria', 'Insubrian'],
    [-194, 'Cisalpina', 'Cisalpine'], [-42, 'Roma', 'Roman'], [476, 'Italia', 'Italic'],
    [568, 'Langobardia', 'Lombard', OWN], [774, 'Francia', 'Frankish'], [888, 'Italia', 'Italic'],
    [1167, 'Lombardia', 'Lombard'], [1395, 'Milan', 'Milanese'], [1797, 'Cisalpina', 'Cisalpine'],
    [1815, 'Lombardy-Venetia', 'Lombardo-Venetian'], [1861, 'Italy', 'Italian'],
  ],
  VENICE: [
    [-3400, 'Remedello', 'Remedello'], [-2200, 'Polada', 'Polada'], [-1650, 'Terramare', 'Terramare'],
    [-950, 'Este', 'Atestine'], [-182, 'Venetia', 'Venetic'], [697, 'Venice', 'Venetian', OWN],
    [1797, 'Lombardy-Venetia', 'Lombardo-Venetian'], [1866, 'Italy', 'Italian'],
  ],
  SPAIN: [
    [-3200, 'Los Millares', 'Millaran'], [-2500, 'Ciempozuelos', 'Ciempozuelos'], [-1700, 'Cogotas', 'Cogotas'],
    [-600, 'Celtiberia', 'Celtiberian'], [-133, 'Hispania', 'Hispanic'], [418, 'Visigoths', 'Visigothic'],
    [711, 'al-Andalus', 'Andalusi'], [1085, 'Castilla', 'Castilian'], [1516, 'Espana', 'Spanish', OWN],
  ],
  IBERIA: [
    [-4500, 'Almeria', 'Almerian'], [-3200, 'Los Millares', 'Millaran'], [-2200, 'El Argar', 'Argaric'],
    [-1300, 'Segre', 'Segre'], [-750, 'Iberia', 'Iberian', OWN], [-218, 'Hispania', 'Hispanic'],
    [475, 'Visigoths', 'Visigothic'], [714, 'al-Andalus', 'Andalusi'], [801, 'Barcelona', 'Catalan'],
    [1162, 'Aragon', 'Aragonese'], [1516, 'Espana', 'Spanish'],
  ],
  PORTUGAL: [
    [-2700, 'Vila Nova', 'Vila Nova'], [-800, 'Lusitania', 'Lusitanian'], [411, 'Suebia', 'Suebic'],
    [585, 'Visigoths', 'Visigothic'], [711, 'al-Andalus', 'Andalusi'], [868, 'Portucale', 'Portucalense'],
    [1139, 'Portugal', 'Portuguese', OWN],
  ],
  // The Balkans and the Danube
  THRACE: [
    [-6200, 'Karanovo', 'Karanovo'], [-4000, 'Cernavoda', 'Cernavoda'], [-3200, 'Ezero', 'Ezero'],
    [-1500, 'Thrace', 'Thracian', OWN], [-480, 'Odrysia', 'Odrysian', OWN], [46, 'Thracia', 'Thracian'],
    [395, 'Byzantium', 'Byzantine'], [1185, 'Tarnovo', 'Bulgarian'], [1364, 'Rumelia', 'Rumelian'],
    [1878, 'Bulgaria', 'Bulgarian'],
  ],
  BULGARIA: [
    [-4600, 'Varna', 'Varna'], [-4000, 'Cernavoda', 'Cernavoda'], [-3200, 'Ezero', 'Ezero'], [-1500, 'Thrace', 'Thracian'],
    [-500, 'Getae', 'Getic'], [-29, 'Moesia', 'Moesian'], [395, 'Byzantium', 'Byzantine'],
    [681, 'Bulgaria', 'Bulgarian', OWN], [1018, 'Paristrion', 'Paristrian'], [1185, 'Tarnovo', 'Bulgarian'],
    [1396, 'Rumelia', 'Rumelian'], [1878, 'Bulgaria', 'Bulgarian', OWN],
  ],
  SERBIA: [
    [-5700, 'Vinca', 'Vinca'], [-4500, 'Bubanj', 'Bubanj'], [-3200, 'Kostolac', 'Kostolac'], [-3000, 'Vucedol', 'Vucedol'],
    [-2200, 'Vatin', 'Vatin'], [-1500, 'Paracin', 'Paracin'], [-1100, 'Triballi', 'Triballian'],
    [-279, 'Scordisci', 'Scordiscan'], [-15, 'Moesia', 'Moesian'], [395, 'Byzantium', 'Byzantine'],
    [600, 'Sclaveni', 'Sclavenian'], [780, 'Serbia', 'Serbian'], [1018, 'Byzantium', 'Byzantine'],
    [1180, 'Raska', 'Rascian'], [1459, 'Smederevo', 'Smederevan'], [1804, 'Serbia', 'Serbian', OWN],
  ],
  HUNGARY: [
    [-4500, 'Tiszapolgar', 'Tiszapolgar'], [-4000, 'Bodrogkeresztur', 'Bodrogkeresztur'], [-3600, 'Baden', 'Baden'],
    [-2800, 'Vucedol', 'Vucedol'], [-2200, 'Nagyrev', 'Nagyrev'], [-2000, 'Vatya', 'Vatya'], [-1400, 'Duna', 'Duna'],
    [-1300, 'Dunantul', 'Dunantul'], [-800, 'Hallstatt', 'Hallstatt'], [-400, 'Eravisci', 'Eraviscan'],
    [9, 'Pannonia', 'Pannonian'], [433, 'Huns', 'Hunnic'], [454, 'Ostrogoths', 'Ostrogothic'], [526, 'Lombards', 'Lombard'],
    [568, 'Avars', 'Avar'], [803, 'Francia', 'Frankish'], [895, 'Magyars', 'Magyar'], [1000, 'Hungary', 'Hungarian', OWN],
    [1541, 'Budin', 'Budin'], [1686, 'Hungary', 'Hungarian', OWN],
  ],
  // Western and Northern Europe
  GAUL: own(GAUL, 'Gauls'),
  FRENCHEMPIRE: own(GAUL, 'France'),
  NORMAN: [
    ...until(GAUL, -450), [-450, 'Armorica', 'Armorican'], [-50, 'Gallia', 'Gallo-Roman'], [486, 'Neustria', 'Neustrian'],
    [911, 'Normandie', 'Norman', OWN], [1204, 'France', 'French'],
  ],
  BELGAE: [
    [-4400, 'Michelsberg', 'Michelsberg'], [-3100, 'Seine-Oise-Marne', 'Seine-Oise-Marne'], [-2500, 'Rhenus', 'Rhenish'],
    [-1600, 'Hagenau', 'Hagenau'], [-1300, 'Mosella', 'Mosella'], [-800, 'Hallstatt', 'Hallstatt'],
    [-480, 'Marne', 'Marnian'], [-300, 'Belgae', 'Belgic', OWN], [-50, 'Belgica', 'Belgic'], [486, 'Austrasia', 'Austrasian'],
    [843, 'Francia', 'Frankish'], [1022, 'Champagne', 'Champenois'], [1314, 'France', 'French'],
  ],
  FRANKS: [
    [-4400, 'Michelsberg', 'Michelsberg'], [-3500, 'Wartberg', 'Wartberg'], [-2800, 'Saale', 'Saale'],
    [-2500, 'Rhenus', 'Rhenish'], [-1600, 'Hagenau', 'Hagenau'], [-1300, 'Mosella', 'Mosella'],
    [-800, 'Hallstatt', 'Hallstatt'], [-450, 'Eburones', 'Eburonian'], [-50, 'Germania', 'Germanic'],
    [406, 'Ripuaria', 'Ripuarian'], [509, 'Austrasia', 'Austrasian'], [751, 'Francia', 'Frankish', OWN],
    [843, 'Lotharingia', 'Lotharingian'], [959, 'Lotharingia', 'Lorrainer'], [1190, 'Rheinland', 'Rhenish'],
    [1815, 'Preussen', 'Prussian'], [1871, 'Germany', 'German'],
  ],
  DUTCH: [
    [-5300, 'Swifterbant', 'Swifterbant'], [-3500, 'Vlaardingen', 'Vlaardingen'], [-2500, 'Veluwe', 'Veluwe'],
    [-1870, 'Hilversum', 'Hilversum'], [-500, 'Frisii', 'Frisian'], [-50, 'Batavia', 'Batavian'], [400, 'Frisia', 'Frisian'],
    [734, 'Francia', 'Frankish'], [880, 'Holland', 'Hollandic'], [1581, 'Nederland', 'Dutch', OWN],
  ],
  BELGIUM: [
    [-4400, 'Michelsberg', 'Michelsberg'], [-3100, 'Seine-Oise-Marne', 'Seine-Oise-Marne'], [-2500, 'Scaldis', 'Scaldis'],
    [-1870, 'Hilversum', 'Hilversum'], [-1050, 'Mosella', 'Mosella'], [-800, 'Hallstatt', 'Hallstatt'],
    [-450, 'Nervii', 'Nervian'], [-50, 'Belgica', 'Belgic'], [358, 'Toxandria', 'Salian'], [486, 'Austrasia', 'Austrasian'],
    [843, 'Lotharingia', 'Lotharingian'], [1003, 'Brabant', 'Brabantine'], [1430, 'Burgundy', 'Burgundian'],
    [1482, 'Belgica', 'Belgic'], [1795, 'France', 'French'], [1815, 'Netherlands', 'Netherlandish'],
    [1830, 'Belgium', 'Belgian', OWN],
  ],
  BRITONS: own(BRITAIN, 'Britannia'),
  ENGLAND: own(BRITAIN, 'England'),
  GREATBRITAIN: own(BRITAIN, 'Great Britain'),
  PICTISH: own(SCOTLAND, 'Pictland'),
  CALEDONIA: own(SCOTLAND, 'Alba'),
  SCOTLAND: own(SCOTLAND, 'Scotland'),
  GAELS: own(IRELAND, 'Eriu'),
  IRELAND: own(IRELAND, 'Eire'),
  IRELANDMODERN: own(IRELAND, 'Ireland'),
  SUEBI: own(BRANDENBURG, 'Suebia'),
  PRUSSIA: own(BRANDENBURG, 'Preussen'),
  NORDIC: [
    [-5300, 'Ertebolle', 'Ertebolle'], [-3950, 'Sarup', 'Sarup'], [-2800, 'Jylland', 'Jutish'],
    [-2350, 'Limfjord', 'Limfjord'], [-1700, 'Nordic', 'Nordic', OWN], [-500, 'Cimbria', 'Cimbrian'], [1, 'Jylland', 'Jutish'],
    [500, 'Danes', 'Danish'], [936, 'Denmark', 'Danish'],
  ],
  SWEDEN: [
    [-4000, 'Skane', 'Skane'], [-3200, 'Ajvide', 'Ajvide'], [-2800, 'Malardalen', 'Malardalen'],
    [-1700, 'Nordic', 'Nordic'], [-500, 'Suiones', 'Suionic'], [550, 'Vendel', 'Vendel'], [793, 'Svitjod', 'Svea'],
    [1164, 'Sverige', 'Swedish', OWN],
  ],
  ICELAND: [[-1700, 'Nordic', 'Nordic'], [400, 'Hordaland', 'Horder'], [874, 'Iceland', 'Icelandic', OWN]],
  // Eastern Europe
  SLAVIC: [
    [-4000, 'Kujawy', 'Kujawy'], [-3100, 'Kujawy', 'Kujawy'],
    [-2800, 'Dnipro', 'Dnipro'], [-1900, 'Trzciniec', 'Trzciniec'], [-700, 'Milograd', 'Milograd'],
    [-200, 'Zarubintsy', 'Zarubintsy'], [200, 'Kyiv', 'Kyiv'], [450, 'Slavs', 'Slavic', OWN], [700, 'Dulebes', 'Dulebian'],
    [981, 'Rus', 'Rus'], [1240, 'Volhynia', 'Volhynian'], [1340, 'Lithuania', 'Lithuanian'],
    [1569, 'Rzeczpospolita', 'Polish'], [1795, 'Rossiya', 'Russian'], [1917, 'Ukraine', 'Ukrainian'],
  ],
  RUS: own(DNIEPER, 'Rus'),
  RUSSIA: [
    [-5000, 'Lyalovo', 'Lyalovo'], [-3650, 'Volosovo', 'Volosovo'], [-2900, 'Fatyanovo', 'Fatyanovo'],
    [-1500, 'Pozdnyakovo', 'Pozdnyakovo'], [-700, 'Dyakovo', 'Dyakovo'], [750, 'Vyatichi', 'Vyatich'],
    [1125, 'Suzdalia', 'Suzdalian'], [1283, 'Muscovy', 'Muscovite'], [1547, 'Rossiya', 'Russian', OWN],
  ],
  // North America
  AMERICA: [
    [-3000, 'Potomac', 'Potomac'], [-1200, 'Potomac', 'Potomac'], [-500, 'Potomac', 'Potomac'],
    [200, 'Potomac', 'Potomac'], [900, 'Potomac', 'Potomac'], [1570, 'Tsenacommacah', 'Powhatan'],
    [1607, 'Virginia', 'Virginian'], [1776, 'America', 'American', OWN],
  ],
  MISSISSIPPIAN: [
    [-3500, 'Ouachita', 'Ouachita'], [-1700, 'Ouachita', 'Ouachita'], [-1000, 'Ohiiyo', 'Ohiiyo'],
    [-200, 'Ohiiyo', 'Ohiiyo'], [400, 'Misi-ziibi', 'Mississippian'], [800, 'Misi-ziibi', 'Mississippian', OWN],
    [1350, 'Oneota', 'Oneota'], [1673, 'Illinois', 'Illinois'], [1783, 'America', 'American'],
  ],
  SHAWNEE: [
    [-3000, 'Ohiiyo', 'Ohiiyo'], [-800, 'Ohiiyo', 'Ohiiyo'], [-100, 'Ohiiyo', 'Ohiiyo'],
    [500, 'Ohiiyo', 'Ohiiyo'], [1000, 'Ohiiyo', 'Ohiiyo'], [1680, 'Shaawanwaki', 'Shawnee', OWN],
    [1803, 'Ohio', 'Ohioan'],
  ],
  MOHAWK: [
    [-4000, 'Kanienkeh', 'Kanienkehaka'], [-1000, 'Kanienkeh', 'Kanienkehaka'], [-400, 'Kanienkeh', 'Kanienkehaka'],
    [1000, 'Owasco', 'Owasco'], [1350, 'Kanienkeh', 'Kanienkehaka', OWN], [1450, 'Haudenosaunee', 'Haudenosaunee', OWN],
    [1784, 'New York', 'New Yorker'],
  ],
  ALGONQUIN: [
    [-4000, 'Kichi Sibi', 'Kichi Sibi'], [-1000, 'Kichi Sibi', 'Kichi Sibi'], [-400, 'Kichi Sibi', 'Kichi Sibi'],
    [1000, 'Omamiwinini', 'Algonquin', OWN],
  ],
  INNU: [[-7000, 'Nitassinan', 'Innu'], [1, 'Nitassinan', 'Innu'], [1500, 'Nitassinan', 'Innu', OWN]],
  INUIT: [
    [-2500, 'Tuniit', 'Tuniit'], [-500, 'Tuniit', 'Tuniit'], [1200, 'Kalaallit Nunaat', 'Kalaallit'],
    [1600, 'Inuit Nunangat', 'Inuit', OWN],
  ],
  ATHABASKANS: [[-4500, 'Denendeh', 'Dene'], [-650, 'Taltheilei', 'Taltheilei'], [1700, 'Denendeh', 'Dene', OWN]],
  HAIDA: [[-7000, 'Gwaii Haanas', 'Haida'], [-3000, 'Haida Gwaii', 'Haida'], [500, 'Haida Gwaii', 'Haida', OWN]],
  LAKHOTA: [
    [-4000, 'Mni Sota', 'Mni Sota'], [-3000, 'Mni Sota', 'Mni Sota'], [-1000, 'Mni Sota', 'Mni Sota'], [200, 'Mni Sota', 'Mni Sota'],
    [1650, 'Kiowa', 'Kiowa'], [1776, 'Lakhota', 'Lakota', OWN],
  ],
  // These are regional cultural labels, not a single line of rulers. Colonial claims
  // did not dissolve the distinct Pueblo communities or turn them into one state.
  OSHARA: own(SOUTHWEST, 'Oshara'),
  PUEBLO: own(SOUTHWEST, 'Pueblo'),
  NAVAJO: [
    ...until(SOUTHWEST, 1050), [1050, 'Gallina', 'Gallina'], [1500, 'Dinetah', 'Dine', OWN],
    [1868, 'Dine Bikeyah', 'Dine', OWN],
  ],
  APACHE: [
    [-5000, 'Cochise', 'Cochise'], [200, 'Mogollon', 'Mogollon'], [1500, 'Apachería', 'Apache', OWN],
    [1886, 'Apache', 'Apache', OWN],
  ],
  // Mesoamerica and the Caribbean
  NAHUATL: own(BASIN_OF_MEXICO, 'Tollan', 'Culhuacan'),
  AZTEC: own(BASIN_OF_MEXICO, 'Mexica'),
  MEXICO: own(BASIN_OF_MEXICO, 'Mexico'),
  MAYA: [
    [-2000, 'Swasey', 'Swasey'], [-1000, 'Mamom', 'Mamom'], [-350, 'Chicanel', 'Chicanel'], [250, 'Maya', 'Maya', OWN],
    [900, 'Itza', 'Itza'], [1220, 'Mayapan', 'Mayapan'], [1441, 'Mayab', 'Mayab'], [1542, 'Yucatan', 'Yucatecan'],
  ],
  GUATEMALA: [
    [-1500, 'Kaminaljuyu', 'Kaminaljuyu'], [1225, 'Qumarkaj', 'Kiche'], [1470, 'Iximche', 'Kaqchikel'],
    [1524, 'Guatemala', 'Guatemalan', OWN],
  ],
  PURUPECHA: [
    [-1500, 'El Openo', 'Openo'], [-500, 'Chupicuaro', 'Chupicuaro'], [300, 'Loma Alta', 'Loma Alta'],
    [900, 'Uacusecha', 'Uacusecha'], [1350, 'Irechekua', 'Purepecha', OWN], [1530, 'Nueva Espana', 'Novohispanic'],
    [1821, 'Mexico', 'Mexican'],
  ],
  TAINO: own(HISPANIOLA, 'Taino'),
  DOMINICAN: [...until(HISPANIOLA, 1493), [1496, 'Santo Domingo', 'Dominican'], [1844, 'Dominicana', 'Dominican', OWN]],
  HAITI: [
    ...until(HISPANIOLA, 1200), [1200, 'Xaragua', 'Taino'], [1492, 'Hispaniola', 'Hispaniolan'],
    [1697, 'Saint-Domingue', 'Dominguan'], [1804, 'Haiti', 'Haitian', OWN],
  ],
  PIRATEREPUBLIC: [
    [600, 'Ostiones', 'Ostionoid'], [800, 'Lucayos', 'Lucayan'], [1648, 'Eleuthera', 'Eleutheran'],
    [1670, 'Bahamas', 'Bahamian'], [1706, 'Nassau', 'Nassauvian', OWN], [1718, 'Bahamas', 'Bahamian'],
  ],
  // South America
  INCA: [
    [-8000, 'Lauricocha', 'Lauricocha'], [-2300, 'Kotosh', 'Kotosh'], [-1000, 'Marcavalle', 'Marcavalle'],
    [-700, 'Chanapata', 'Chanapata'], [200, 'Qotakalli', 'Qotakalli'], [600, 'Wari', 'Wari'], [1000, 'Killke', 'Killke'],
    [1200, 'Qosqo', 'Cusco'], [1438, 'Tawantinsuyu', 'Inca', OWN], [1533, 'Peru', 'Peruvian'],
  ],
  CARALANS: [
    [-3500, 'Caral', 'Caralan', OWN], [-1800, 'Sechin', 'Sechin'], [-900, 'Chavin', 'Chavin'], [-200, 'Lima', 'Lima'],
    [650, 'Wari', 'Wari'], [1000, 'Chancay', 'Chancay'], [1470, 'Tawantinsuyu', 'Inca'], [1533, 'Peru', 'Peruvian'],
  ],
  ORINOCO: [
    [-2100, 'Saladero', 'Saladoid'], [-1000, 'Barrancas', 'Barrancoid'], [500, 'Arauquin', 'Arauquinoid'],
    [1595, 'Guayana', 'Guayanese'], [1830, 'Venezuela', 'Venezuelan'],
  ],
  GRANCOLOMBIA: [
    [-10000, 'Abra', 'Abriense'], [-3000, 'Aguazuque', 'Aguazuque'], [-800, 'Herrera', 'Herrera'], [800, 'Muisca', 'Muisca'],
    [1538, 'Nueva Granada', 'Neogranadine'], [1819, 'Gran Colombia', 'Gran Colombian', OWN], [1831, 'Colombia', 'Colombian'],
  ],
  BRAZIL: [[-6000, 'Sambaqui', 'Sambaqui'], [1000, 'Pindorama', 'Tupi'], [1534, 'Brasil', 'Brazilian', OWN]],
};

// Other spellings of a people's name that share one timeline.
export const POLITY_KEY_ALIASES = {
  ROMAN: 'ROME', GREEK: 'GREECE', EGYPTIAN: 'EGYPT', PERSIAN: 'PERSIA', AKSUMITE: 'AKSUM', MAYAN: 'MAYA',
  CARTHAGINIAN: 'CARTHAGE', ASSYRIAN: 'ASSYRIA', GAULS: 'GAUL', MONGOL: 'MONGOLIA', SPANISH: 'SPAIN', AMERICAN: 'AMERICA',
  FRANCE: 'FRENCHEMPIRE', FRENCH: 'FRENCHEMPIRE', BRITAIN: 'GREATBRITAIN', BRITISH: 'GREATBRITAIN', ENGLISH: 'ENGLAND',
  PRUSSIAN: 'PRUSSIA', RUSSIAN: 'RUSSIA', JAPAN: 'MEIJI', JAPANESE: 'MEIJI', MEXICAN: 'MEXICO', KOREA: 'JOSEON',
  KOREAN: 'JOSEON', OTTOMAN: 'OTTOMANS', THAI: 'SIAM', VIETNAM: 'DAIVIET', VIETNAMESE: 'DAIVIET', INDONESIAN: 'INDONESIA',
  BRAZILIAN: 'BRAZIL', SWEDISH: 'SWEDEN', PORTUGUESE: 'PORTUGAL', NETHERLANDS: 'DUTCH',
  EIRE: 'IRELAND', AMAZIGH: 'BERBER', PICTS: 'PICTISH', PAPACY: 'PAPALSTATES', GOTURKS: 'XIONGNU',
  KAZAKHS: 'KAZAKH', SELJUKS: 'SELJUK', SLAVS: 'SLAVIC', PUREPECHA: 'PURUPECHA',
  DOMINICANREPUBLIC: 'DOMINICAN',
};

// Selectable Ages, not the dates of the historical peoples (Heian and GoTurks, for example, are Antiquity choices).
export const CIV_POLITY_AGES = Object.fromEntries(Object.keys(CIV_POLITY_TIMELINES).map(key => [key, 'ANTIQUITY']));
for (const [age, keys] of [
  ['EXPLORATION', `ABBASID ALMOHADS AYUTTHAYA AZTEC BULGARIA BYZANTIUM CALEDONIA CHOLA DAIVIET DUTCH ENGLAND
    FLORENCE FRANKS GORYEO HAWAII ICELAND INCA INUIT IRELAND KHWARAZMIANS LAKHOTA LOMBARDS MADAGASCAR MAJAPAHIT
    MING MOHAWK MONGOLIA NAVAJO NORMAN PAPALSTATES PIRATEREPUBLIC PUEBLO PURUPECHA RUS SELJUK SENGOKU SHAWNEE
    SONGHAI SPAIN TAINO TIMURIDS VENICE ZIMBABWE`],
  ['MODERN', `AFGHANISTAN AMERICA APACHE ASHANTI BELGIUM BERBER BRAZIL BUGANDA DOMINICAN FRENCHEMPIRE GRANCOLOMBIA
    GREATBRITAIN GUATEMALA HAIDA HAITI HUNGARY INDONESIA IRELANDMODERN JOSEON KAZAKH MEIJI MEXICO MUGHAL NEPAL
    OTTOMANS POLAND PORTUGAL PRUSSIA QAJAR QING RUSSIA SCOTLAND SERBIA SIAM SWEDEN TAHITI VATICAN WAFDISTEGYPT`],
]) for (const key of keys.trim().split(/\s+/)) CIV_POLITY_AGES[key] = age;

// Broad local naming proxies when a map-derived name would borrow a later selectable civilization's identity.
// Eire is deliberately also the Antiquity geographic form, rather than a claim about a prehistoric endonym.
export const EARLY_GEOGRAPHIC_ROOTS = {
  SCOTLAND: { ANTIQUITY: ['Scotii', 'Scotii'], EXPLORATION: ['Alba', 'Alban'] },
  IRELAND: { ANTIQUITY: ['Eire', 'Irish'] },
  IRELANDMODERN: { ANTIQUITY: ['Eire', 'Irish'], EXPLORATION: ['Eire', 'Irish'] },
  POLAND: { ANTIQUITY: ['Lechia', 'Lechitic'], EXPLORATION: ['Polska', 'Polish'] },
};

export const CIV_POLITY_NAMES = {
  IRELAND: 'Eire', IRELANDMODERN: 'Ireland', FRENCHEMPIRE: 'France', GREATBRITAIN: 'Great Britain',
  WAFDISTEGYPT: 'Wafdist Egypt', PAPALSTATES: 'Papacy', PIRATEREPUBLIC: 'Pirate Republic',
  GRANCOLOMBIA: 'Gran Colombia', DOMINICAN: 'Dominican Republic', BERBER: 'Amazigh', PICTISH: 'Picts',
  XIONGNU: 'GoTurks', KAZAKH: 'Kazakhs', SELJUK: 'Seljuks', SLAVIC: 'Slavic', PURUPECHA: 'Purepecha',
};

const timelineByType = new Map();
// The timeline for a civilization type such as CIVILIZATION_GREECE or CIVILIZATION_ANTHRO_BRITONS, or null.
export function polityTimeline(civType) {
  let timeline = timelineByType.get(civType);
  if (timeline !== undefined) return timeline;
  const key = String(civType || '').replace(/^CIVILIZATION_/i, '').replace(/[^a-z0-9]/gi, '').toUpperCase().replace(/^ANTHRO/, '');
  timeline = CIV_POLITY_TIMELINES[POLITY_KEY_ALIASES[key] || key] || null;
  timelineByType.set(civType, timeline);
  return timeline;
}
// Index of the entry in force in `year`: the last one that has begun, found by bisection.
export function polityIndexAt(timeline, year) {
  let low = 0, high = timeline.length - 1;
  while (low < high) {
    const middle = (low + high + 1) >> 1;
    if (timeline[middle][0] <= year) low = middle; else high = middle - 1;
  }
  return low;
}
// The [startYear, root, adjective, own?] entry a people bears in `year`, or null when the people or year is unknown.
export function polityRootAt(civType, year) {
  if (!Number.isFinite(year)) return null;
  const timeline = polityTimeline(civType);
  return timeline ? timeline[polityIndexAt(timeline, year)] : null;
}
export function polityYearLabel(year) {
  return year < 0 ? `${-year} BCE` : `${year} CE`;
}
// "Borne from 1600 BCE until 1100 BCE" for the entry at `index`.
export function politySpanLabel(timeline, index) {
  const from = index > 0 ? ` from ${polityYearLabel(timeline[index][0])}` : '';
  const next = timeline[index + 1];
  return `Borne${from}${next ? ` until ${polityYearLabel(next[0])}` : from ? ' onward' : ' in every year'}`;
}

const AGE_CALENDARS = { ANTIQUITY: ['AGE_ANTIQUITY', -4000], EXPLORATION: ['AGE_EXPLORATION', 400], MODERN: ['AGE_MODERN', 1750] };
// The Age a calendar year falls in.
export function calendarEraKey(year) {
  return year < AGE_CALENDARS.EXPLORATION[1] ? 'ANTIQUITY' : year < AGE_CALENDARS.MODERN[1] ? 'EXPLORATION' : 'MODERN';
}
// A year for a turn whose chronicle carries no date: the Age's own span of years, crossed evenly over `ageTurns` turns
// and never overrun by a longer Age. Null when the Age itself is unknown.
export function ageCalendarYear(eraKey, turn = 1, ageTurns = 200) {
  const calendar = AGE_CALENDARS[eraKey];
  if (!calendar) return null;
  const age = REALISTIC_AGES[calendar[0]], elapsed = Math.max(0, (Number(turn) || 1) - 1);
  return Math.floor(calendar[1] + age.turns * age.yearsPerTurn * elapsed / Math.max(ageTurns, elapsed + 1));
}
