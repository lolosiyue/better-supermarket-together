using System.Collections.Generic;
using System.Linq;

namespace BetterSupermarketTogether;

// Merchandising order is independent of the game's unlock batches and restocking groups.
// M keys are manufactured products. X is deliberately excluded from selling space.
internal static class MarketCatalog
{
    internal sealed class Department
    {
        internal string Code, Chinese, English, Tip, TipEnglish;
        internal string Title(bool english) => english ? English : Chinese;
        internal bool Sales => Code != "X" && Code != "?";
    }
    internal sealed class Section
    {
        internal Department Zone;
        internal string Chinese, English;
        internal int Order;
        internal string Title(bool english) => english ? English : Chinese;
    }

    internal static readonly List<Department> Zones = new List<Department>();
    private static readonly Dictionary<string, Section> Map = new Dictionary<string, Section>();
    private static readonly Section Unknown = new Section {
        Zone = new Department { Code="?", Chinese="待分類", English="Unsorted", Tip="請確認新增商品", TipEnglish="Check new products" },
        Chinese="待分類", English="Unsorted", Order=int.MaxValue
    };

    internal static Section Find(string key) => Map.TryGetValue(key, out var s) ? s : Unknown;
    internal static string Key(int id, bool crafted) => (crafted ? "M" : "") + id;
    internal static string Fixture(int type, bool crafted, bool en)
    {
        string name = type switch {
            0 => en ? "Shelf" : "常溫架",
            1 => en ? "Chiller" : "冷藏櫃",
            2 => en ? "Freezer" : "冷凍櫃",
            3 => en ? "Produce" : "蔬果架",
            4 => en ? "Pegboard" : "吊掛架",
            _ => (en ? "Type " : "架型 ") + type
        };
        return crafted ? (en ? "Craft " : "自製") + name : name;
    }
    private static void Zone(string code, string chinese, string english, string tip, string tipEnglish)
    {
        Zones.Add(new Department { Code=code, Chinese=chinese, English=english, Tip=tip, TipEnglish=tipEnglish });
    }
    private static void Bay(string chinese, string english, string keys)
    {
        foreach (string k in keys.Split(' '))
            Map.Add(k, new Section { Zone=Zones.Last(), Chinese=chinese, English=english, Order=Map.Count });
    }

    static MarketCatalog()
    {

        Zone("A", "蔬菜水果", "Produce", "入口展台，袋裝馬鈴薯靠近根莖菜", "At entry, bagged potatoes beside root vegetables");
        Bay("鮮果", "Fruit", "191 192 193 194 195 196 197 198 199 200 201 202 209 210 211 213 304");
        Bay("蔬菜", "Vegetables", "203 204 205 206 212 300 301 302 303 305");
        Bay("根莖", "Roots", "207 208 31");

        Zone("B", "麵包甜點", "Bakery", "入口另一側，連接早餐與熟食", "At entry beside breakfast and deli");
        Bay("麵包", "Bread", "11 M0 M1 M2 M3 M4 M5 M6 M8");
        Bay("西點", "Pastries", "115 126 M7 M9 M10");
        Bay("蛋糕與派", "Cakes and pies", "M11 M12 M13 M14 M15 M16 M24 M25 M26");

        Zone("C", "鮮肉禽類", "Meat", "沿冷藏牆，與即食區分櫃", "On the cold wall, separate from prepared foods");
        Bay("牛肉", "Beef", "127 128 129");
        Bay("雞肉", "Chicken", "130 131");

        Zone("D", "海鮮熟食", "Deli & seafood", "靠近鮮肉與麵包，自製熟食另設冷櫃", "By meat and bakery with a crafted deli case");
        Bay("壽司", "Sushi", "146 147");
        Bay("海鮮", "Seafood", "148 149");
        Bay("火腿", "Ham", "132 133");
        Bay("輕食", "Salads and sandwiches", "M17 M18 M19");
        Bay("即食餐", "Ready meals", "M20 M21 M22 M23");

        Zone("E", "乳品雞蛋", "Dairy & eggs", "冷藏牆接早餐區，常溫奶與蛋放端架", "By breakfast, shelf-stable milk and eggs on the end");
        Bay("牛奶與蛋", "Milk and eggs", "48 21");
        Bay("奶油", "Butter", "49 6");
        Bay("起司", "Cheese", "43 44 45 50 51 52");
        Bay("優格", "Yogurt", "46 47 53");

        Zone("F", "水與飲品", "Drinks", "常溫架接飲料冷櫃，盡頭放自製冰沙", "Water and juice lead into chilled drinks, smoothies at the end");
        Bay("飲用水", "Water", "1 38 39");
        Bay("果汁", "Juice", "8 13");
        Bay("整包汽水", "Soda packs", "54 55 56");
        Bay("瓶裝汽水", "Bottled soda", "57 58 59 60 227 228 229");
        Bay("即飲茶", "Iced tea", "230 231 232");
        Bay("冷萃咖啡", "Cold brew", "233");
        Bay("能量飲料", "Energy drinks", "234 235 236 237 238 239 240");
        Bay("冰沙", "Smoothies", "M29");

        Zone("G", "酒類", "Alcohol", "飲品區外側獨立一排，節慶酒放端頭", "Separate aisle by drinks, holiday bottles at the end");
        Bay("啤酒", "Beer", "162 163 164 165 166 171");
        Bay("葡萄酒", "Wine", "168 169 170");
        Bay("烈酒", "Spirits", "167 172 173 174 175");
        Bay("節慶酒", "Holiday drinks", "327 328");
        Bay("手工酒", "Craft spirits", "M35 M36 M37 M38");
        Bay("雞尾酒", "Cocktails", "M39 M40 M41 M42 M43 M44");

        Zone("H", "早餐沖泡", "Breakfast", "靠近麵包與乳品，茶包和咖啡並排", "By bakery and dairy, tea beside coffee");
        Bay("穀物麥片", "Cereal", "2 18 37");
        Bay("果醬抹醬", "Sweet spreads", "110 116 123 117 106");
        Bay("咖啡可可", "Coffee and cocoa", "20 32 35 107");
        Bay("茶包花茶", "Tea and infusions", "140 141 142 143 144 145");

        Zone("I", "米麵糧油", "Pantry", "中央主走道，米麵接調味和罐頭", "Centre aisle, staples then condiments and cans");
        Bay("米與薯泥", "Rice and mash", "3 33 34 30");
        Bay("義大利麵", "Pasta", "0 16 26 36");
        Bay("食用油", "Cooking oil", "9 29");
        Bay("調味醬料", "Seasoning and sauces", "4 12 10 14 15");
        Bay("鹹抹醬", "Savoury spreads", "17 22");
        Bay("蔬豆罐頭", "Canned vegetables", "134 136 252 254 256 257");
        Bay("魚肉與湯罐", "Canned meals", "135 253 255");

        Zone("J", "烘焙材料", "Baking", "米麵走道旁，糖與麵粉相鄰", "Next to pantry, flour beside sugar");
        Bay("麵粉澱粉", "Flour and starch", "7 19 23 316 318");
        Bay("糖類", "Sugar", "5 24 25 27 28 40 41 42 320");
        Bay("烘焙配料", "Baking aids", "314 315 317 319 321");

        Zone("K", "零食堅果", "Snacks", "飲品對面，節慶商品集中在端架", "Opposite drinks with seasonal endcaps");
        Bay("鹹零食", "Salty snacks", "108 118 125 M28");
        Bay("餅乾", "Biscuits", "104 113 114 120 121 M27");
        Bay("糖果巧克力", "Candy and chocolate", "109 112 119 124");
        Bay("堅果", "Nuts", "306 307 308 309 311 312");
        Bay("果乾", "Dried fruit", "310 313");
        Bay("節慶糖餅", "Holiday treats", "322 323 324 325 326 329 330 331 332 M30 M31 M32 M33 M34");

        Zone("L", "冷凍冰品", "Frozen", "通往結帳的冷凍櫃，冰淇淋靠外", "Freezers towards checkout, ice cream last");
        Bay("披薩", "Pizza", "61 68 69");
        Bay("薯條", "Fries", "65 66");
        Bay("冷凍蔬菜", "Frozen vegetables", "67 70");
        Bay("冷凍餐", "Frozen meals", "62 63 64 71 72 73");
        Bay("冰淇淋", "Ice cream", "105 111 122 241 242 243 244 245 246 247 248 249 250 251");

        Zone("M", "個人清潔", "Personal care", "非食品走道，連接藥妝", "Non-food aisle by health");
        Bay("口腔護理", "Dental", "74");
        Bay("洗手沐浴", "Bath and soap", "76 79 81 87 88");
        Bay("洗髮", "Shampoo", "77 78 82 83 84");

        Zone("N", "藥妝保健", "Health", "鄰近個人清潔，與食品分開", "By personal care, apart from food");
        Bay("急救消毒", "First aid", "176 177 180");
        Bay("常備藥品", "Medicines", "178 179 181 182 188");
        Bay("營養補充", "Supplements", "183 184 185 186 187");
        Bay("護膚防曬", "Skincare", "189 190");

        Zone("O", "嬰幼用品", "Baby", "藥妝旁，奶粉與尿布分架", "By health, split feeding and nappies");
        Bay("副食品", "Baby food", "214 215 216 217");
        Bay("配方奶", "Formula", "218 219");
        Bay("尿布", "Nappies", "220 221 222 223");
        Bay("嬰兒清潔", "Baby care", "89 224 225 226");

        Zone("P", "居家清潔", "Household", "靠倉庫的非食品走道，與食品分開", "Non-food aisle by storage, apart from food");
        Bay("紙品", "Paper goods", "75 80 85 86");
        Bay("洗衣", "Laundry", "90 91 93 97 98 101");
        Bay("廚衛清潔", "Cleaning", "92 94 95 96 100 102 103");
        Bay("防蟲", "Pest control", "99");

        Zone("Q", "寵物用品", "Pet care", "居家區端頭，獨立於食品罐頭", "Household endcap, away from canned groceries");
        Bay("貓食", "Cat food", "137 138");
        Bay("狗糧", "Dog food", "139");

        Zone("R", "書籍", "Books", "結帳附近，鄰近電子用品", "Near checkout beside electronics");
        Bay("書籍", "Books", "150 151 152 153 154 155 156 157 158 159 160 161");

        Zone("S", "電子用品", "Electronics", "結帳視線內，小配件與主機相鄰", "By checkout, accessories beside devices");
        Bay("電池", "Batteries", "281 282 283 284");
        Bay("手機與配件", "Phone and accessories", "285 286 287");
        Bay("電腦周邊", "Peripherals", "288 289 290 291 292");
        Bay("隨身碟", "Flash drives", "293 294 295 296");
        Bay("影音遊戲", "Audio and gaming", "297 298 299");

        Zone("T", "園藝", "Garden", "外側角落，盆土放在工具架旁", "Outer corner, soil and pots by tools");
        Bay("蔬果種子", "Food seeds", "258 259 260 261 262 263 264 265 266 267");
        Bay("花草種子", "Flower seeds", "268 269 270 271 272");
        Bay("園藝工具", "Tools", "273 274 275 276");
        Bay("盆土肥料", "Pots and soil", "277 278 279 280");

        Zone("X", "生產耗材", "Supplies", "留在生產部，另計耗材", "Production supplies, excluded from sales totals");
        Bay("生產袋", "Production bags", "333 334 335 336 337 338");
        Zones.Add(Unknown.Zone);
    }
}
