using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// A soldier's own name, made of parts, in Chinese part by part (src/i18n/words.js personalName over src/i18n/names-parts.js, whose tables these are): the longest run of words found
    /// first; East Asian names run together, any other with the transliteration's dot; a title or rank after the name; a token with a digit kept as it is, run onto the part before it.
    /// All or nothing: a name with a part not in the tables is null (it stays English). Beside them the few battle sides' names the web leaves in English.
    /// </summary>
    public static class NameParts
    {
        /// <summary>Sides' and battles' names with no Chinese in the web's own tables.</summary>
        private static readonly Dictionary<string, string> Sides = new Dictionary<string, string>
        {
            ["The kingdom of Jerusalem"] = "耶路撒冷王国军", ["The French"] = "法军", ["The English"] = "英军", ["The Emperor's army"] = "皇帝军", ["Gough's force"] = "郭富部英军",
            ["Imperial Army"] = "帝国陆军", ["Nanjing"] = "南京",
        };

        /// <summary>NAME_PARTS_EAST: Chinese, Japanese, Korean, Xiongnu, Manchu and Mongol parts, run together.</summary>
        private static readonly Dictionary<string, string> East = new Dictionary<string, string>
        {
            ["Liang"] = "梁", ["He"] = "何", ["Wong"] = "黄", ["Lai"] = "黎", ["Tam"] = "谭", ["Mak"] = "麦", ["Ho"] = "何", ["Lo"] = "卢", ["Ah-fook"] = "阿福",
            ["Ah-sing"] = "阿成", ["Kam"] = "锦", ["Wing"] = "荣", ["Yau"] = "有", ["Cheung"] = "祥", ["Hing"] = "兴", ["Sang"] = "生", ["Wah"] = "华", ["Kwong"] = "光",
            ["Unit"] = "型", ["Wang"] = "王", ["Li"] = "李", ["Zhang"] = "张", ["Liu"] = "刘", ["Chen"] = "陈", ["Yang"] = "杨", ["Zhao"] = "赵", ["Huang"] = "黄", ["Zhou"] = "周",
            ["Wu"] = "吴", ["Qi"] = "戚", ["Luo"] = "罗", ["Zhu"] = "朱", ["Ma"] = "马", ["Sun"] = "孙", ["Qian"] = "钱", ["Xu"] = "徐", ["Tang"] = "唐", ["Gao"] = "高",
            ["Shen"] = "沈", ["Yu"] = "俞", ["Lin"] = "林", ["Ye"] = "叶", ["Mao"] = "毛", ["Hong"] = "洪", ["Han"] = "韩", ["Gongsun"] = "公孙", ["Lu"] = "路", ["Cheng"] = "程",
            ["Su"] = "苏", ["Wei"] = "卫", ["Guo"] = "郭", ["Peng"] = "彭", ["Da"] = "大", ["Er"] = "二", ["San"] = "三", ["Si"] = "四", ["Hu"] = "虎", ["Bao"] = "宝",
            ["Shun"] = "顺", ["Gui"] = "贵", ["Fu"] = "福", ["Ming"] = "明", ["Biao"] = "彪", ["Yong"] = "勇", ["Zhen"] = "振", ["Fei"] = "飞", ["Kai"] = "凯", ["Lei"] = "雷",
            ["Meng"] = "猛", ["Tai"] = "泰", ["Guang"] = "广", ["Qing"] = "青", ["Chong"] = "充", ["Ping"] = "平", ["Gan"] = "敢", ["Jian"] = "建", ["Bo"] = "博", ["Xiang"] = "襄",
            ["Hai"] = "海", ["Zhi"] = "直", ["Dong"] = "东", ["Lang"] = "郎", ["Shan"] = "山", ["Laosan"] = "老三", ["Erlang"] = "二郎", ["Xiaoliu"] = "小六", ["Dagou"] = "大狗",
            ["Shuanzhu"] = "拴柱", ["Tiezhu"] = "铁柱", ["Goudan"] = "狗蛋", ["Laowu"] = "老五", ["Wang Wu"] = "王五", ["Wang Liu"] = "王六", ["Li Wu"] = "李五", ["Li Liu"] = "李六",
            ["Zhang Wu"] = "张五", ["Zhang Liu"] = "张六", ["Liu Wu"] = "刘五", ["Liu Liu"] = "刘六", ["Chen Wu"] = "陈五", ["Chen Liu"] = "陈六", ["Yang Wu"] = "杨五",
            ["Yang Liu"] = "杨六", ["Zhao Wu"] = "赵五", ["Zhao Liu"] = "赵六", ["Huang Wu"] = "黄五", ["Huang Liu"] = "黄六", ["Zhou Wu"] = "周五", ["Zhou Liu"] = "周六",
            ["Wu Wu"] = "吴五", ["Wu Liu"] = "吴六", ["Qi Wu"] = "戚五", ["Qi Liu"] = "戚六", ["Luo Wu"] = "罗五", ["Luo Liu"] = "罗六", ["Li Cheng"] = "李成", ["Li Wei"] = "李威",
            ["Zhang Cheng"] = "张成", ["Zhang Wei"] = "张威", ["Wang Cheng"] = "王成", ["Wang Wei"] = "王威", ["Zhu Cheng"] = "朱成", ["Zhu Wei"] = "朱威", ["Ma Cheng"] = "马成",
            ["Ma Wei"] = "马威", ["Sun Cheng"] = "孙成", ["Sun Wei"] = "孙威", ["Qian Cheng"] = "钱成", ["Qian Wei"] = "钱威", ["Xu Cheng"] = "徐成", ["Xu Wei"] = "徐威",
            ["Tang Cheng"] = "唐成", ["Tang Wei"] = "唐威", ["Gao Cheng"] = "高成", ["Gao Wei"] = "高威", ["Shen Cheng"] = "沈成", ["Shen Wei"] = "沈威", ["Yu Cheng"] = "俞成",
            ["Yu Wei"] = "俞威", ["Xu Ma"] = "徐麻子", ["Wang Ma"] = "王麻子", ["Lin Ma"] = "林麻子", ["Chen Ma"] = "陈麻子", ["Huang Ma"] = "黄麻子", ["Ye Ma"] = "叶麻子",
            ["Mao Ma"] = "毛麻子", ["Hong Ma"] = "洪麻子", ["Wang Zhi"] = "汪直", ["Xu Hai"] = "徐海", ["Kenji"] = "健二", ["Takeshi"] = "武", ["Daisuke"] = "大辅", ["Ryota"] = "亮太",
            ["Shin"] = "伸", ["Hiroshi"] = "浩", ["Kazuo"] = "和夫", ["Tetsu"] = "哲", ["Goro"] = "五郎", ["Masa"] = "正", ["Mori"] = "森", ["Kuroda"] = "黑田", ["Ishida"] = "石田",
            ["Sato"] = "佐藤", ["Ono"] = "小野", ["Fujita"] = "藤田", ["Endo"] = "远藤", ["Kanda"] = "神田", ["Ii"] = "井伊", ["Honda"] = "本多", ["Shimazu"] = "岛津",
            ["Kobayakawa"] = "小早川", ["Ōtani"] = "大谷", ["Ukita"] = "宇喜多", ["Hosokawa"] = "细川", ["Katō"] = "加藤", ["Fukushima"] = "福岛", ["Konishi"] = "小西",
            ["Sanada"] = "真田", ["Naomasa"] = "直政", ["Tadakatsu"] = "忠胜", ["Yoshihiro"] = "义弘", ["Hideaki"] = "秀秋", ["Yoshitsugu"] = "吉继", ["Hideie"] = "秀家",
            ["Nagamasa"] = "长政", ["Tadaoki"] = "忠兴", ["Kiyomasa"] = "清正", ["Masanori"] = "正则", ["Yukimura"] = "幸村", ["Takatora"] = "高虎", ["Miyamoto"] = "宫本",
            ["Sasaki"] = "佐佐木", ["Ito"] = "伊藤", ["Okada"] = "冈田", ["Kato"] = "加藤", ["Abe"] = "安倍", ["Ueda"] = "上田", ["Jubei"] = "十兵卫", ["Kojiro"] = "小次郎",
            ["Gonbei"] = "权兵卫", ["Sakon"] = "左近", ["Hanzo"] = "半藏", ["Tadashi"] = "正", ["Isamu"] = "勇", ["Genji"] = "源次", ["Tasuke"] = "太助", ["Yosaku"] = "与作",
            ["Hachibei"] = "八兵卫", ["Jinbei"] = "甚兵卫", ["Mohei"] = "茂兵卫", ["Sukeroku"] = "助六", ["Kyūbei"] = "久兵卫", ["Genta"] = "源太", ["Heiji"] = "平次", ["Magoroku"] = "孙六",
            ["Sakubei"] = "作兵卫", ["Ōishi"] = "大石", ["Horibe"] = "堀部", ["Yoshida"] = "吉田", ["Hara"] = "原", ["Onodera"] = "小野寺", ["Kataoka"] = "片冈", ["Isogai"] = "矶贝",
            ["Tominomori"] = "富森", ["Hazama"] = "间", ["Fuwa"] = "不破", ["Takebayashi"] = "武林", ["Ōtaka"] = "大高", ["Kanzaki"] = "神崎", ["Okano"] = "冈野",
            ["Muramatsu"] = "村松", ["Sugino"] = "杉野", ["Yasubei"] = "安兵卫", ["Chūzaemon"] = "忠左卫门", ["Sōemon"] = "总右卫门", ["Jūnai"] = "十内", ["Gengoemon"] = "源五右卫门",
            ["Jūrōzaemon"] = "十郎左卫门", ["Sukeemon"] = "助右卫门", ["Jūjirō"] = "十次郎", ["Kazuemon"] = "数右卫门", ["Tadashichi"] = "唯七", ["Gengo"] = "源吾", ["Yogorō"] = "与五郎",
            ["Kin'emon"] = "金右卫门", ["Kihei"] = "喜兵卫", ["Jūheiji"] = "十平次", ["Chikara"] = "主税", ["Kobayashi"] = "小林", ["Shimizu"] = "清水", ["Torii"] = "鸟居",
            ["Suga"] = "须贺", ["Saitō"] = "斋藤", ["Shindō"] = "新藤", ["Yamayoshi"] = "山吉", ["Ōsuga"] = "大须贺", ["Kasahara"] = "笠原", ["Makino"] = "牧野", ["Niimi"] = "新见",
            ["Sakai"] = "酒井", ["Heihachirō"] = "平八郎", ["Ikkaku"] = "一学", ["Risuke"] = "理助", ["Heihachi"] = "平八", ["Kunai"] = "宫内", ["Genjirō"] = "源次郎",
            ["Shinpachi"] = "新八", ["Jirōzaemon"] = "次郎左卫门", ["Chōsaku"] = "长作", ["Yaichi"] = "弥市", ["Sōzaemon"] = "惣左卫门", ["Denkichi"] = "传吉", ["Kirino"] = "桐野",
            ["Beppu"] = "别府", ["Murata"] = "村田", ["Henmi"] = "边见", ["Ikegami"] = "池上", ["Shinohara"] = "篠原", ["Nakashima"] = "中岛", ["Ijichi"] = "伊地知",
            ["Kawaguchi"] = "川口", ["Nomura"] = "野村", ["Tokunaga"] = "德永", ["Saigō"] = "西乡", ["Toshiaki"] = "利秋", ["Shinsuke"] = "晋介", ["Jūrōta"] = "十郎太",
            ["Shirō"] = "四郎", ["Kunimoto"] = "国干", ["Takeo"] = "武雄", ["Masaharu"] = "正治", ["Hachirō"] = "八郎", ["Tamotsu"] = "保", ["Kōtarō"] = "幸太郎",
            ["Kichinosuke"] = "吉之助", ["Tanaka"] = "田中", ["Suzuki"] = "铃木", ["Satō"] = "佐藤", ["Takahashi"] = "高桥", ["Watanabe"] = "渡边", ["Itō"] = "伊藤",
            ["Yamamoto"] = "山本", ["Nakamura"] = "中村", ["Matsumoto"] = "松本", ["Tarō"] = "太郎", ["Jirō"] = "次郎", ["Saburō"] = "三郎", ["Heikichi"] = "平吉",
            ["Kichitarō"] = "吉太郎", ["Genzō"] = "源藏", ["Tokuji"] = "德治", ["Matsuzō"] = "松藏", ["Ushinosuke"] = "丑之助", ["Kamekichi"] = "龟吉", ["Torakichi"] = "虎吉",
            ["Sōkichi"] = "宗吉", ["Jōmyō"] = "净妙", ["Raigō"] = "赖豪", ["Kakuban"] = "觉鑁", ["Ichirai"] = "一来", ["Shinsai"] = "真济", ["Ryōen"] = "良圆", ["Gyōnen"] = "凝然",
            ["Kenshin"] = "贤信", ["Dōkyō"] = "道镜", ["Shūen"] = "修圆", ["Kim"] = "金", ["Yizhixie"] = "伊稚斜", ["Hunye"] = "浑邪", ["Xiutu"] = "休屠", ["Zhaoxin"] = "赵信",
            ["Bizhi"] = "比治", ["Tuqi"] = "屠耆", ["Huyan"] = "呼衍", ["Lan"] = "兰", ["Xubu"] = "须卜", ["Qiulin"] = "丘林", ["Gulu"] = "谷蠡", ["Hanxie"] = "韩邪", ["Wuwei"] = "乌维",
            ["Juqu"] = "且渠", ["Akdun"] = "阿克敦", ["Baturu"] = "巴图鲁", ["Mergen"] = "墨尔根", ["Hūsun"] = "胡逊", ["Erdemu"] = "额尔德穆", ["Fulu"] = "福禄", ["Sure"] = "苏勒",
            ["Kicebe"] = "齐车贝", ["Ilan"] = "伊兰", ["Duin"] = "杜音", ["Tulai"] = "图赖", ["Gaha"] = "噶哈", ["Batu"] = "拔都", ["Bayar"] = "巴雅尔", ["Ganbold"] = "甘宝勒德",
            ["Temür"] = "帖木儿", ["Toghon"] = "脱欢", ["Bolad"] = "孛罗", ["Arslan"] = "阿尔斯兰", ["Esen"] = "也先", ["Sübe"] = "速别", ["Khasar"] = "哈撒儿", ["Jochi"] = "术赤",
            ["Mönke"] = "蒙哥",
        };

        /// <summary>NAME_PARTS: every other part, joined with the dot; an empty one drops a particle.</summary>
        private static readonly Dictionary<string, string> Parts = new Dictionary<string, string>
        {
            ["Brown"] = "布朗", ["James"] = "詹姆斯", ["George"] = "乔治", ["Patrick"] = "帕特里克", ["Michael"] = "迈克尔", ["Samuel"] = "塞缪尔", ["Smith"] = "史密斯", ["Kelly"] = "凯利", ["Murphy"] = "墨菲",
            ["Walker"] = "沃克", ["Wilson"] = "威尔逊", ["Hughes"] = "休斯", ["Taylor"] = "泰勒", ["Byrne"] = "伯恩", ["Campbell"] = "坎贝尔", ["Ramaswamy"] = "拉马斯瓦米",
            ["Muniappa"] = "穆尼亚帕", ["Venkata"] = "文卡塔", ["Subbiah"] = "苏比亚", ["Kuppusamy"] = "库普萨米", ["Shaik"] = "谢赫", ["Abdul"] = "阿卜杜勒", ["Narayan"] = "纳拉扬",
            ["Chinnaswamy"] = "钦纳斯瓦米", ["Govinda"] = "戈文达", ["Naidu"] = "奈杜", ["Pillai"] = "皮莱", ["Khan"] = "汗", ["Rao"] = "拉奥", ["Reddy"] = "雷迪", ["Mudali"] = "穆达利",
            ["Beg"] = "贝格", ["Chetty"] = "切蒂",
            ["Anselm"] = "安瑟姆", ["Bertil"] = "贝蒂尔", ["Casimir"] = "卡西米尔", ["Dorian"] = "多里安", ["Evrard"] = "埃夫拉尔", ["Fulk"] = "富尔克", ["Gaspard"] = "加斯帕尔",
            ["Hilarion"] = "希拉里翁", ["Jorund"] = "约伦德", ["Lucan"] = "卢坎", ["Marek"] = "马雷克", ["Nestor"] = "涅斯托尔", ["Otmar"] = "奥特马尔", ["Pell"] = "佩尔", ["Quirin"] = "奎林",
            ["Radim"] = "拉迪姆", ["Sever"] = "塞维尔", ["Tobiah"] = "托比亚", ["Adela"] = "阿德拉", ["Brigida"] = "布丽吉达", ["Clemence"] = "克莱芒丝", ["Dagny"] = "达格妮",
            ["Edith"] = "伊迪丝", ["Fenna"] = "芬娜", ["Gisela"] = "吉塞拉", ["Hedda"] = "海达", ["Ilse"] = "伊尔莎", ["Jutta"] = "尤塔", ["Katrin"] = "卡特琳", ["Liesl"] = "莉泽尔",
            ["Maren"] = "玛伦", ["Odile"] = "奥迪尔", ["Petra"] = "佩特拉", ["Ragna"] = "拉格娜", ["Sabine"] = "萨宾", ["Tilde"] = "蒂尔德", ["Aldo"] = "阿尔多", ["Bram"] = "布拉姆",
            ["Cass"] = "卡斯", ["Dario"] = "达里奥", ["Emil"] = "埃米尔", ["Felix"] = "费利克斯", ["Goran"] = "戈兰", ["Hugo"] = "雨果", ["Ivo"] = "伊沃", ["Jonas"] = "约纳斯",
            ["Kenta"] = "健太", ["Luca"] = "卢卡", ["Mateo"] = "马特奥", ["Niko"] = "尼科", ["Omar"] = "奥马尔", ["Pavel"] = "帕维尔", ["Rafe"] = "拉夫", ["Silas"] = "赛拉斯",
            ["Tariq"] = "塔里克", ["Ugo"] = "乌戈", ["Ada"] = "埃达", ["Bea"] = "贝娅", ["Cleo"] = "克莱奥", ["Dana"] = "达娜", ["Eva"] = "伊娃", ["Freya"] = "弗蕾亚", ["Gia"] = "吉娅",
            ["Hana"] = "花", ["Ines"] = "伊内斯", ["Jade"] = "杰德", ["Kira"] = "琪拉", ["Lena"] = "莉娜", ["Mila"] = "米拉", ["Nora"] = "诺拉", ["Orla"] = "奥拉", ["Pia"] = "皮娅",
            ["Rosa"] = "罗莎", ["Sana"] = "纱奈", ["Tess"] = "泰丝", ["Vera"] = "薇拉", ["the Miller"] = "磨坊主", ["the Smith"] = "铁匠", ["the Thatcher"] = "苫房匠",
            ["the Carter"] = "车夫", ["the Cooper"] = "箍桶匠", ["the Tanner"] = "皮匠", ["the Fletcher"] = "箭匠", ["the Reeve"] = "庄头", ["Wat"] = "瓦特", ["Hob"] = "霍布",
            ["Jack"] = "杰克", ["Tom"] = "汤姆", ["Will"] = "威尔", ["Hal"] = "哈尔", ["Ned"] = "内德", ["Dick"] = "迪克", ["Piers"] = "皮尔斯", ["Roger"] = "罗杰", ["Simkin"] = "西姆金",
            ["Gib"] = "吉布", ["Jankin"] = "扬金", ["Hodge"] = "霍奇", ["Col"] = "科尔", ["Adam"] = "亚当", ["Thatcher"] = "撒切尔", ["Reaper"] = "里珀", ["Ploughman"] = "普劳曼",
            ["Shepherd"] = "谢泼德", ["Hayward"] = "海沃德", ["Gleaner"] = "格里纳", ["Carter"] = "卡特", ["Thresher"] = "思雷舍", ["Ditcher"] = "迪切尔", ["Lean"] = "利恩",
            ["Crust"] = "克拉斯特", ["Hollow"] = "霍洛", ["Reyes"] = "雷耶斯", ["Cole"] = "科尔", ["Novak"] = "诺瓦克", ["Burke"] = "伯克", ["Ortiz"] = "奥尔蒂斯", ["Hale"] = "黑尔",
            ["Kowalski"] = "科瓦尔斯基", ["Price"] = "普赖斯", ["Walsh"] = "沃尔什", ["Okafor"] = "奥卡福", ["Herrera"] = "埃雷拉", ["Miller"] = "米勒", ["Johnson"] = "约翰逊",
            ["Nguyen"] = "阮", ["Davis"] = "戴维斯", ["Garcia"] = "加西亚", ["Wright"] = "赖特", ["Thompson"] = "汤普森", ["Jackson"] = "杰克逊", ["Lopez"] = "洛佩斯", ["Jan"] = "扬",
            ["Pieter"] = "彼得", ["Hendrik"] = "亨德里克", ["Willem"] = "威廉", ["Cornelis"] = "科内利斯", ["Thomas"] = "托马斯", ["Jacob"] = "雅各布", ["Dirk"] = "德克", ["Pedel"] = "佩德尔",
            ["Coyett"] = "科耶特", ["de Vries"] = "德·弗里斯", ["Jansen"] = "扬森", ["van Dam"] = "范·达姆", ["Bakker"] = "巴克", ["Visser"] = "菲瑟", ["de Graaf"] = "德·格拉夫",
            ["Pedro"] = "佩德罗", ["Gonzalo"] = "贡萨洛", ["Juan"] = "胡安", ["Diego"] = "迭戈", ["Alonso"] = "阿隆索", ["Andrés"] = "安德烈斯", ["Francisco"] = "弗朗西斯科",
            ["Hernán"] = "埃尔南", ["Rodrigo"] = "罗德里戈", ["Martín"] = "马丁", ["de Alvarado"] = "德·阿尔瓦拉多", ["de Sandoval"] = "德·桑多瓦尔", ["de Olid"] = "德·奥利德", ["Díaz"] = "迪亚斯",
            ["de Ordaz"] = "德·奥尔达斯", ["de Ávila"] = "德·阿维拉", ["de Tapia"] = "德·塔皮亚", ["Velázquez"] = "贝拉斯克斯", ["de Lugo"] = "德·卢戈", ["Núñez"] = "努涅斯",
            ["Cuauhtli"] = "夸乌特利", ["Ocelotl"] = "奥塞洛特尔", ["Mazatl"] = "马萨特尔", ["Tochtli"] = "托奇特利", ["Yaotl"] = "亚奥特尔", ["Tecuani"] = "特夸尼", ["Huitzil"] = "维齐尔",
            ["Matlal"] = "马特拉尔", ["Coaxoch"] = "科阿肖奇", ["Tenoch"] = "特诺奇", ["Waman"] = "瓦曼", ["Kusi"] = "库西", ["Titu"] = "蒂图", ["Amaru"] = "阿马鲁", ["Rumi"] = "鲁米",
            ["Wayna"] = "瓦伊纳", ["Sinchi"] = "辛奇", ["Kuntur"] = "昆图尔", ["Puma"] = "普马", ["Illapa"] = "伊利亚帕", ["Atoq"] = "阿托克", ["Wari"] = "瓦里", ["Yupanki"] = "尤潘基",
            ["Kapaq"] = "卡帕克", ["Rimachi"] = "里马奇", ["Paukar"] = "保卡尔", ["Sullka"] = "苏利卡", ["Tupaq"] = "图帕克", ["Maywa"] = "迈瓦", ["Chalco"] = "查尔科", ["Quispe"] = "基斯佩",
            ["Mayta"] = "迈塔", ["Wallpa"] = "瓦利帕", ["Rawa"] = "拉瓦", ["Jean"] = "让", ["Gabriele"] = "加布里埃莱", ["Antoine"] = "安托万", ["Pierre"] = "皮埃尔", ["Andrea"] = "安德烈亚",
            ["Nicholas"] = "尼古拉斯", ["Louis"] = "路易", ["de Lorgue"] = "德·洛尔格", ["Tadini"] = "塔迪尼", ["de Bidoux"] = "德·比杜", ["de Barbaran"] = "德·巴尔巴朗", ["Docwra"] = "多克拉",
            ["de Grolée"] = "德·格罗莱", ["Martinengo"] = "马丁嫩戈", ["Hussey"] = "赫西", ["de Toledo"] = "德·托莱多", ["de Morel"] = "德·莫雷尔", ["Mehmed"] = "穆罕默德", ["Ahmed"] = "艾哈迈德",
            ["Mustafa"] = "穆斯塔法", ["Hasan"] = "哈桑", ["Hüseyin"] = "侯赛因", ["Ali"] = "阿里", ["Yusuf"] = "优素福", ["İbrahim"] = "易卜拉欣", ["Süleyman"] = "苏莱曼", ["Osman"] = "奥斯曼",
            ["Davud"] = "达武德", ["İskender"] = "伊斯坎德尔", ["Ağa"] = "阿迦", ["Gaius"] = "盖乌斯", ["Lucius"] = "卢基乌斯", ["Quintus"] = "昆图斯", ["Marcus"] = "马库斯", ["Titus"] = "提图斯",
            ["Aulus"] = "奥卢斯", ["Publius"] = "普布利乌斯", ["Gnaeus"] = "格奈乌斯", ["Sextus"] = "塞克斯图斯", ["Julius Vindex"] = "尤利乌斯·文德克斯", ["Flavius Sabinus"] = "弗拉维乌斯·萨比努斯",
            ["Ulpius Atto"] = "乌尔皮乌斯·阿托", ["Claudius Bato"] = "克劳狄乌斯·巴托", ["Valerius Dacus"] = "瓦莱里乌斯·达库斯", ["Aelius Verax"] = "埃利乌斯·维拉克斯", ["Octavius"] = "屋大维",
            ["Petronius"] = "佩特罗尼乌斯", ["Vargunteius"] = "瓦尔贡泰乌斯", ["Censorinus"] = "肯索里努斯", ["Ignatius"] = "伊格纳提乌斯", ["Cassius"] = "卡西乌斯", ["Megabacchus"] = "梅加巴库斯",
            ["Coponius"] = "科波尼乌斯", ["Egnatius"] = "埃格纳提乌斯", ["Roscius"] = "罗斯基乌斯", ["Flavius"] = "弗拉维乌斯", ["Aurelius"] = "奥勒留", ["Valerius"] = "瓦莱里乌斯",
            ["Julius"] = "尤利乌斯", ["Claudius"] = "克劳狄乌斯", ["Maximus"] = "马克西穆斯", ["Severus"] = "塞维鲁", ["Victor"] = "维克托", ["Ursus"] = "乌尔苏斯", ["Dagalaifus"] = "达加莱弗斯",
            ["Bonitus"] = "博尼图斯", ["Sabinianus"] = "萨比尼亚努斯", ["Gaudentius"] = "高登提乌斯", ["Iovinus"] = "约维努斯", ["Merobaudes"] = "梅罗鲍德斯", ["de Beauchamp"] = "德·博尚",
            ["de Courtenay"] = "德·考特尼", ["de Mowbray"] = "德·莫布雷", ["Montagu"] = "蒙塔古", ["de Vere"] = "德·维尔", ["Fitzalan"] = "菲查伦", ["Percy"] = "珀西", ["Neville"] = "内维尔",
            ["de Clifford"] = "德·克利福德", ["Holland"] = "霍兰", ["John"] = "约翰", ["William"] = "威廉", ["Hugh"] = "休", ["Robert"] = "罗伯特", ["Richard"] = "理查",
            ["Ralph"] = "拉尔夫", ["Guy"] = "盖伊", ["Henry"] = "亨利", ["Walter"] = "沃尔特", ["Simon"] = "西蒙", ["Rob"] = "罗布", ["Archer"] = "阿彻", ["Baker"] = "贝克",
            ["Cotton"] = "科顿", ["Fowler"] = "福勒", ["Mason"] = "梅森", ["Ward"] = "沃德", ["Turner"] = "特纳", ["Webb"] = "韦布", ["Fletcher"] = "弗莱彻", ["Bowyer"] = "鲍耶",
            ["Wode"] = "伍德", ["Lyttle"] = "利特尔", ["Smyth"] = "史密斯", ["Gamage"] = "甘米奇", ["Dafydd"] = "戴维兹", ["Hywel"] = "休厄尔", ["Ieuan"] = "耶万", ["Gruffydd"] = "格鲁菲兹",
            ["Rhys"] = "里斯", ["Madog"] = "马多格", ["Owain"] = "欧文", ["Llywelyn"] = "卢埃林", ["Gwilym"] = "格威利姆", ["ap"] = "阿普", ["Bleda"] = "布列达", ["Ellac"] = "埃拉克",
            ["Dengizich"] = "邓吉兹克", ["Ernak"] = "埃尔纳克", ["Edeko"] = "埃德科", ["Onegesius"] = "奥涅格修斯", ["Berik"] = "贝里克", ["Eskam"] = "埃斯卡姆", ["Kursik"] = "库尔西克",
            ["Basik"] = "巴西克", ["Atakam"] = "阿塔卡姆", ["Uldin"] = "乌尔丁", ["Charaton"] = "卡拉顿", ["Oebarsius"] = "奥巴修斯", ["Thorismund"] = "托里斯蒙德", ["Theoderic"] = "狄奥多里克",
            ["Frideric"] = "弗里德里克", ["Euric"] = "尤里克", ["Athaulf"] = "阿陶尔夫", ["Wallia"] = "瓦利亚", ["Sigeric"] = "西格里克", ["Fritigern"] = "弗里提根", ["Athanaric"] = "阿塔纳里克",
            ["Wittigis"] = "维蒂吉斯", ["Gunthamund"] = "贡塔蒙德", ["Hildebrand"] = "希尔德布兰德", ["Wulfila"] = "乌尔菲拉", ["Sigismer"] = "西吉斯默", ["Vercassivellaunus"] = "韦尔卡西维劳努斯",
            ["Litaviccus"] = "利塔维库斯", ["Commius"] = "康缪斯", ["Dumnorix"] = "杜姆诺里克斯", ["Cingetorix"] = "辛格托里克斯", ["Epasnactus"] = "埃帕斯纳克图斯", ["Andecombogius"] = "安德孔博吉乌斯",
            ["Viridomarus"] = "维里多马鲁斯", ["Eporedorix"] = "埃波雷多里克斯", ["Cotuatus"] = "科图阿图斯", ["Silaces"] = "西拉凯斯", ["Arsaces"] = "阿尔沙克", ["Pacorus"] = "帕科鲁斯",
            ["Mithridates"] = "米特拉达梯", ["Vardanes"] = "瓦尔达尼斯", ["Gotarzes"] = "戈塔尔泽斯", ["Phraates"] = "弗拉特斯", ["Orodes"] = "奥罗德斯", ["Vologases"] = "沃洛加西斯",
            ["Artabanus"] = "阿尔塔巴努斯", ["Osaces"] = "奥萨凯斯", ["Sinnaces"] = "辛纳凯斯", ["Abdagases"] = "阿布达加西斯", ["Monaeses"] = "莫纳西斯", ["Guillaume"] = "纪尧姆",
            ["Charles"] = "夏尔", ["Jacques"] = "雅克", ["Philippe"] = "菲利普", ["Raoul"] = "拉乌尔", ["de Croÿ"] = "德·克罗伊", ["d'Albret"] = "达尔布雷", ["de Rambures"] = "德·朗布尔",
            ["de Bournonville"] = "德·布尔农维尔", ["de Montmorency"] = "德·蒙莫朗西", ["de Bacqueville"] = "德·巴克维尔", ["de Hangest"] = "德·昂热斯特", ["d'Aumont"] = "多蒙",
            ["de Lannoy"] = "德·拉努瓦", ["de Saveuse"] = "德·萨沃斯", ["Arnaud"] = "阿尔诺", ["Bernard"] = "贝尔纳", ["Guilhem"] = "纪廉", ["Peyre"] = "佩尔", ["Ramon"] = "拉蒙",
            ["Bertrand"] = "贝特朗", ["Sans"] = "桑斯", ["Joan"] = "茹安", ["de Lescun"] = "德·莱斯屈恩", ["Barrère"] = "巴雷尔", ["Lafitte"] = "拉菲特", ["Cazaux"] = "卡佐",
            ["Labat"] = "拉巴", ["Pujol"] = "普若尔", ["Darrigrand"] = "达里格朗", ["Lacoste"] = "拉科斯特", ["Hans"] = "汉斯", ["Ueli"] = "乌埃利", ["Heini"] = "海尼", ["Rudolf"] = "鲁道夫",
            ["Jörg"] = "约尔格", ["Kaspar"] = "卡斯帕", ["Peter"] = "彼得", ["Werner"] = "维尔纳", ["von Uri"] = "冯·乌里", ["Zurbriggen"] = "楚尔布里根", ["Ammann"] = "阿曼",
            ["Kälin"] = "凯林", ["Stauffacher"] = "施陶法赫", ["Imhof"] = "因霍夫", ["Schwarzmurer"] = "施瓦茨穆雷尔", ["Winkelried"] = "温克尔里德", ["Jakob"] = "雅各布", ["Lienhard"] = "林哈德",
            ["Wolf"] = "沃尔夫", ["Michel"] = "米歇尔", ["Konrad"] = "康拉德", ["Sebastian"] = "塞巴斯蒂安", ["Ulrich"] = "乌尔里希", ["Schertlin"] = "舍特林", ["Frundsberg"] = "弗伦茨贝格",
            ["Weber"] = "韦伯", ["Kessler"] = "凯斯勒", ["Gruber"] = "格鲁伯", ["Bauer"] = "鲍尔", ["Vogt"] = "福格特", ["Raidt"] = "赖特", ["de"] = "德", ["du"] = "迪", ["le"] = "勒",
            ["la"] = "拉", ["Gérard"] = "热拉尔", ["Ridefort"] = "里德福尔", ["Hugues"] = "于格", ["Renaud"] = "雷诺", ["Baudouin"] = "博杜安", ["Gautier"] = "戈蒂耶", ["Amaury"] = "阿莫里",
            ["Eudes"] = "厄德", ["Josselin"] = "若斯兰", ["Thierry"] = "蒂埃里", ["Aimery"] = "艾默里", ["Onfroi"] = "翁弗鲁瓦", ["Ramla"] = "拉姆拉", ["d'Ibelin"] = "迪伯林",
            ["Sidon"] = "西顿", ["Brie"] = "布里", ["Tibériade"] = "提比里亚", ["Mailly"] = "马伊", ["Bethsan"] = "贝特桑", ["Blanchegarde"] = "布朗什加德", ["Petit"] = "珀蒂",
            ["Lydda"] = "吕大", ["Toron"] = "托龙", ["Césarée"] = "凯撒利亚", ["Sunqur"] = "松古尔", ["Aybak"] = "艾伯克", ["Qaymaz"] = "凯马兹", ["Toghril"] = "脱斡里勒", ["Qaraja"] = "卡拉贾",
            ["Altunbash"] = "阿勒屯巴什", ["Isa"] = "伊萨", ["Mahmud"] = "马哈茂德", ["Husam"] = "胡萨姆", ["Jawali"] = "贾瓦利", ["al-Kurdi"] = "库尔迪", ["al-Turki"] = "图尔基",
            ["al-Asadi"] = "阿萨迪", ["al-Salahi"] = "萨拉希", ["al-Nasiri"] = "纳西里", ["al-Hakkari"] = "哈卡里", ["al-Halabi"] = "哈拉比", ["al-Dimashqi"] = "迪马什基",
            ["Beaumanoir"] = "博马努瓦", ["Bemborough"] = "本伯勒", ["Alain"] = "阿兰", ["Tinténiac"] = "坦泰尼亚克", ["Rochefort"] = "罗什福尔", ["Yves"] = "伊夫", ["Charruel"] = "沙吕埃尔",
            ["Robin"] = "罗班", ["Raguenel"] = "拉格内尔", ["Huon"] = "于翁", ["Saint-Yvon"] = "圣伊冯", ["Caro"] = "卡罗", ["Bodégat"] = "博德加", ["Olivier"] = "奥利维耶",
            ["Arrel"] = "阿雷尔", ["Geoffroy"] = "若弗鲁瓦", ["Bois"] = "布瓦", ["Rousselet"] = "鲁斯莱", ["Montauban"] = "蒙托邦", ["Tristan"] = "特里斯坦", ["Pestivien"] = "佩斯蒂维安",
            ["Keranrais"] = "凯朗雷", ["Goyon"] = "戈永", ["Roche"] = "罗什", ["Guyon"] = "吉永", ["Pontblanc"] = "蓬布朗", ["Maurice"] = "莫里斯", ["Parc"] = "帕克", ["Sérent"] = "塞朗",
            ["Beaucorps"] = "博科尔", ["Mellon"] = "梅隆", ["Fontenay"] = "丰特奈", ["Lande"] = "朗德", ["Even"] = "埃旺", ["Knolles"] = "诺尔斯", ["Calveley"] = "卡尔夫利",
            ["Croquart"] = "克罗卡尔", ["Belford"] = "贝尔福德", ["Plesington"] = "普莱辛顿", ["Walton"] = "沃尔顿", ["Gaillard"] = "加亚尔", ["Hennequin"] = "埃内甘", ["Guenchamp"] = "冈尚",
            ["Hucheton"] = "于什东", ["Clamaban"] = "克拉马邦", ["Russell"] = "罗素", ["Gaultier"] = "戈蒂埃", ["l'Allemand"] = "拉勒芒", ["Repefort"] = "雷普福尔", ["Jannequin"] = "让内甘",
            ["Betouchamp"] = "贝图尚", ["Helichon"] = "埃利雄", ["Musart"] = "米萨尔", ["Thomelin"] = "托姆兰", ["Belifort"] = "贝利福尔", ["Isannay"] = "伊萨奈", ["Valette"] = "瓦莱特",
            ["Ġużeppi"] = "朱泽皮", ["Mikiel"] = "米基尔", ["Pawlu"] = "保卢", ["Toni"] = "托尼", ["Ġwann"] = "朱万", ["Luqa"] = "卢卡", ["Franġisku"] = "弗朗吉斯库", ["Ċensu"] = "琴苏",
            ["Andrija"] = "安德里亚", ["Nikola"] = "尼古拉", ["Borg"] = "博尔格", ["Camilleri"] = "卡米莱里", ["Vella"] = "韦拉", ["Farrugia"] = "法鲁贾", ["Zammit"] = "扎米特",
            ["Galea"] = "加莱亚", ["Grech"] = "格雷赫", ["Mifsud"] = "米夫苏德", ["Caruana"] = "卡鲁阿纳", ["Bonnici"] = "博尼奇", ["András"] = "安德拉什", ["Miklós"] = "米克洛什",
            ["Tamás"] = "托马什", ["Péter"] = "彼得", ["Pál"] = "帕尔", ["Lőrinc"] = "勒林茨", ["Benedek"] = "贝内德克", ["Demeter"] = "代梅泰尔", ["Dénes"] = "代奈什", ["Mihály"] = "米哈伊",
            ["István"] = "伊什特万", ["János"] = "亚诺什", ["Csák"] = "恰克", ["Aba"] = "奥鲍", ["Gutkeled"] = "古特凯莱德", ["Kán"] = "卡恩", ["Rátót"] = "拉托特",
            ["Hont-Pázmány"] = "洪特-帕兹马尼", ["Héder"] = "赫德尔", ["Pok"] = "波克", ["Tomaj"] = "托马伊", ["Ákos"] = "阿科什", ["Bár-Kalán"] = "巴尔-卡兰", ["Győr"] = "杰尔",
            ["Kovács"] = "科瓦奇", ["Szabó"] = "萨博", ["Varga"] = "瓦尔加", ["Molnár"] = "莫尔纳", ["Takács"] = "陶卡奇", ["Halász"] = "霍拉斯", ["Juhász"] = "尤哈斯", ["Fazekas"] = "福泽卡什",
            ["Aqtay"] = "阿克台", ["Qalawun"] = "盖拉温", ["Baktut"] = "拜克图特", ["Balaban"] = "巴拉班", ["Aydamur"] = "艾达穆尔", ["Sanjar"] = "桑贾尔", ["Kitbugha"] = "基特布哈",
            ["Lajin"] = "拉金", ["Baydara"] = "拜达拉", ["Qutlugh"] = "古特鲁格", ["al-Salihi"] = "萨利希", ["al-Muizzi"] = "穆伊兹", ["al-Bunduqdari"] = "本杜克达里", ["al-Rumi"] = "鲁米",
            ["al-Ashqar"] = "阿什卡尔",
        };

        /// <summary>NAME_TITLES: ranks, titles and places, put after the name.</summary>
        private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
        {
            ["Officer"] = "警员", ["Sgt."] = "中士", ["Cpl."] = "下士", ["Pvt."] = "列兵", ["PFC"] = "一等兵", ["Spc."] = "专业军士", ["Sir"] = "爵士", ["Lord"] = "勋爵", ["Fra"] = "骑士",
            ["Brother"] = "修士", ["Sister"] = "修女", ["Sergeant"] = "军士", ["Messire"] = "大人", ["Sire"] = "老爷", ["Çavuş"] = "传令官", ["Bölükbaşı"] = "队长", ["Hōshi"] = "法师",
            ["Ajari"] = "阿阇梨", ["Bō"] = "坊", ["Hōin"] = "法印", ["Risshi"] = "律师", ["of Tlatelolco"] = "（特拉特洛尔科）", ["of Tlaxcala"] = "（特拉斯卡拉）",
            ["of Tenochtitlan"] = "（特诺奇蒂特兰）", ["of Texcoco"] = "（特斯科科）", ["of Tlacopan"] = "（特拉科潘）", ["of Coyoacan"] = "（科约阿坎）", ["of Ōmi"] = "（近江）",
            ["of Kaga"] = "（加贺）", ["of Yamashiro"] = "（山城）", ["of Mino"] = "（美浓）", ["of Owari"] = "（尾张）", ["of Settsu"] = "（摄津）", ["of Kawachi"] = "（河内）",
            ["of Iga"] = "（伊贺）",
        };

        /// <summary>The name in Chinese, or null where a part of it is not known.</summary>
        public static string Chinese(string english)
        {
            if (string.IsNullOrEmpty(english)) return null;
            if (Sides.TryGetValue(english, out string side)) return side;
            string[] words = english.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            var parts = new List<string>();
            string titles = "";
            bool east = true;
            for (int at = 0; at < words.Length;)
            {
                if (HasDigit(words[at]))
                {
                    if (parts.Count > 0) parts[parts.Count - 1] += words[at]; else parts.Add(words[at]);
                    at++;
                    continue;
                }
                bool found = false;
                for (int end = words.Length; end > at && !found; end--)
                {
                    string run = string.Join(" ", words, at, end - at);
                    if (Titles.TryGetValue(run, out string title)) titles += title;
                    else if (East.TryGetValue(run, out string zh)) { if (zh.Length > 0) parts.Add(zh); }
                    else if (Parts.TryGetValue(run, out zh)) { east = false; if (zh.Length > 0) parts.Add(zh); }
                    else continue;
                    at = end;
                    found = true;
                }
                if (!found) return null;
            }
            return parts.Count == 0 ? null : string.Join(east ? "" : "\u00b7", parts) + titles;
        }

        private static bool HasDigit(string word)
        {
            foreach (char c in word) if (c >= '0' && c <= '9') return true;
            return false;
        }
    }
}
