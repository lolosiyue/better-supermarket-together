using System;
using System.Collections.Generic;

namespace BetterSupermarketTogether;

// Planned coordinates on Layout 3. Codes are planning references, not runtime object IDs.
internal static class PlannerMap
{
    internal sealed class Area
    {
        internal string Code;
        internal float X0,Z0,X1,Z1;
        internal bool Inside(float x,float z)=>x>=X0 && x<=X1 && z>=Z0 && z<=Z1;
    }
    internal sealed class Spot
    {
        internal string Code,Face,Area;
        internal int Stage;
        internal bool Fixed;
        internal float X,Z;
        internal string[] Products;
        internal bool Crafted=>Code[0]=='M'||Code[0]=='V';
    }
    internal static readonly Dictionary<string,Area> Areas=new Dictionary<string,Area>();
    internal static readonly List<Spot> Racks=new List<Spot>();
    internal static readonly Dictionary<string,string> Home=new Dictionary<string,string>();
    private static void Bay(string code,float x,float z,float xx,float zz)=>
        Areas.Add(code,new Area{Code=code,X0=x,Z0=z,X1=xx,Z1=zz});
    private static void Rack(string code,float x,float z,string face,string area,int stage,bool fixedRack,string keys)
    {
        var products=keys.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        Racks.Add(new Spot{Code=code,Face=face,Area=area,X=x,Z=z,Stage=stage,Fixed=fixedRack,Products=products});
        if("WCEM".IndexOf(code[0])>=0)
            for(int j=0;j<products.Length;j++)Home.Add(products[j],code+"."+(j+1));
    }
    internal static bool Open(Spot rack,bool[] storage,bool[] addons)
    {
        bool Has(bool[] flags,int i)=>flags!=null && i>=0 && i<flags.Length && flags[i];
        if(rack.Area.StartsWith("W") && !Has(storage,int.Parse(rack.Area.Substring(1))-1))return false;
        if(rack.Stage==2)return Has(addons,0);
        if(rack.Stage==3)return Has(addons,1);
        if(rack.Stage==4)return Has(addons,1) && Has(addons,3);
        return true;
    }
    static PlannerMap()
    {
        Bay("P", -23.65f, 3.6f, -18.55f, 8.25f);
        Bay("Q", -17.4f, 3.6f, -12.45f, 8.25f);
        Bay("O", -8.6f, 3.6f, -3.55f, 8.25f);
        Bay("M", -23.65f, 9.75f, -15.15f, 14.55f);
        Bay("N", -14.45f, 9.75f, -3.6f, 14.55f);
        Bay("L", 10f, 3.55f, 23.15f, 8.3f);
        Bay("A", 9.55f, 9.75f, 20.35f, 15.5f);
        Bay("E", 20.7f, 9.7f, 25.45f, 15.45f);
        Bay("F", 25.9f, 6.25f, 32.55f, 15.35f);
        Bay("C", 10f, 17.25f, 16.3f, 21.8f);
        Bay("D", 17.45f, 17.25f, 25.45f, 21.8f);
        Bay("B", 26.35f, 17.25f, 32.45f, 21.8f);
        Bay("H", 10f, 23.25f, 16.3f, 28.35f);
        Bay("I", 17.45f, 23.25f, 25.45f, 28.35f);
        Bay("K", 26.35f, 23.25f, 32.8f, 28.35f);
        Bay("J", 10f, 30f, 20.9f, 35.4f);
        Bay("G", 22.1f, 30f, 32.55f, 35.4f);
        Bay("T", 10f, 37.1f, 17.95f, 49.95f);
        Bay("S", 18.8f, 37.1f, 25.65f, 49.95f);
        Bay("R", 27f, 37.1f, 32.55f, 49.95f);
        Bay("F*", 33.6f, 15.6f, 37.4f, 19.25f);
        Bay("D*", 37.8f, 15.6f, 41.55f, 21.75f);
        Bay("B*", 33.55f, 20f, 37.35f, 35.85f);
        Bay("K*", 37.8f, 22.4f, 41.55f, 27.45f);
        Bay("G*", 37.8f, 30.05f, 41.55f, 38.9f);
        Rack("U01", 27.311f, 2.33f, "S", "原倉", 0, false, "");
        Rack("U02", 28.728f, 2.327f, "S", "原倉", 0, false, "");
        Rack("U03", 30.164f, 2.326f, "S", "原倉", 0, false, "");
        Rack("U04", 31.594f, 2.317f, "S", "原倉", 0, false, "");
        Rack("W01", -22.45f, 1.97f, "S", "W11", 1, true, "75 80 85 86 90 91 93 97 98 101");
        Rack("W02", -20.82f, 1.97f, "S", "W11", 1, true, "92 94 95 96 100 102 103 99 74 76");
        Rack("W03", -19.19f, 1.97f, "S", "W11", 1, true, "79 81 87 88 77 78 82 83 84 137");
        Rack("W04", -17.56f, 1.97f, "S", "W10", 1, true, "138 139 176 177 180 178 179 181 182 188");
        Rack("W05", -22.45f, -1.85f, "N", "W11", 1, true, "183 184 185 186 187 189 190 214 215 216");
        Rack("W06", -20.82f, -1.85f, "N", "W11", 1, true, "217 218 219 220 221 222 223 89 224 225");
        Rack("W07", -19.19f, -1.85f, "N", "W11", 1, true, "226");
        Rack("X01", -15.85f, -1.85f, "N", "W10", 1, false, "");
        Rack("X02", -14.22f, -1.85f, "N", "W10", 1, false, "");
        Rack("C01", 25.58f, -1.75f, "N", "原倉", 1, true, "1 38 39 8 13 54 55 56 57 58");
        Rack("C02", 27.21f, -1.75f, "N", "原倉", 1, true, "59 60 227 228 229 230 231 232 233 234");
        Rack("C03", 28.84f, -1.75f, "N", "原倉", 1, true, "235 236 237 238 239 240 61 68 69 65");
        Rack("C04", 30.47f, -1.75f, "N", "原倉", 1, true, "66 67 70 62 63 64 71 72 73 105");
        Rack("C05", 25.58f, -4.5f, "N", "W01", 1, true, "111 122 241 242 243 244 245 246 247 248");
        Rack("C06", 27.21f, -4.5f, "N", "W01", 1, true, "249 250 251 48 21 49 6 43 44 45");
        Rack("C07", 28.84f, -4.5f, "N", "W01", 1, true, "50 51 52 46 47 53 191 192 193 194");
        Rack("C08", 30.47f, -4.5f, "N", "W01", 1, true, "195 196 197 198 199 200 201 202 209 210");
        Rack("C09", 25.58f, -7.7f, "N", "W01", 1, true, "211 213 304 203 204 205 206 212 300 301");
        Rack("C10", 27.21f, -7.7f, "N", "W01", 1, true, "302 303 305 207 208 31 127 128 129 130");
        Rack("C11", 28.84f, -7.7f, "N", "W01", 1, true, "131 146 147 148 149 132 133 3 33 34");
        Rack("C12", 30.47f, -7.7f, "N", "W01", 1, true, "30 0 16 26 36 9 29 4 12 10");
        Rack("E01", 34.55f, 7.75f, "S", "W04", 1, true, "108 118 125 104 113 114 120 121 109 112");
        Rack("E02", 36.18f, 7.75f, "S", "W04", 1, true, "119 124 306 307 308 309 311 312 310 313");
        Rack("E03", 37.81f, 7.75f, "S", "W04", 1, true, "322 323 324 325 326 329 330 331 332 11");
        Rack("E04", 39.44f, 7.75f, "S", "W04", 1, true, "115 126 162 163 164 165 166 171 168 169");
        Rack("E05", 34.55f, 13.8f, "S", "W05", 1, true, "170 167 172 173 174 175 327 328 7 19");
        Rack("E06", 36.18f, 13.8f, "S", "W05", 1, true, "23 316 318 5 24 25 27 28 40 41");
        Rack("E07", 37.81f, 13.8f, "S", "W05", 1, true, "42 320 314 315 317 319 321 258 259 260");
        Rack("E08", 39.44f, 13.8f, "S", "W05", 1, true, "261 262 263 264 265 266 267 268 269 270");
        Rack("E09", 43.55f, 7.75f, "S", "W08", 1, true, "271 272 273 274 275 276 277 278 279 280");
        Rack("E10", 45.18f, 7.75f, "S", "W08", 1, true, "281 282 283 284 285 286 287 288 289 290");
        Rack("E11", 46.81f, 7.75f, "S", "W08", 1, true, "291 292 293 294 295 296 297 298 299 150");
        Rack("E12", 48.44f, 7.75f, "S", "W08", 1, true, "151 152 153 154 155 156 157 158 159 160");
        Rack("E13", 43.55f, 13.8f, "S", "W09", 1, true, "161");
        Rack("C13", 34.55f, 1.65f, "S", "W03", 1, true, "14 15 17 22 134 136 252 254 256 257");
        Rack("C14", 36.18f, 1.65f, "S", "W03", 1, true, "135 253 255 2 18 37 110 116 123 117");
        Rack("C15", 37.81f, 1.65f, "S", "W03", 1, true, "106 20 32 35 107 140 141 142 143 144");
        Rack("C16", 39.44f, 1.65f, "S", "W03", 1, true, "145");
        Rack("Y01", 43.55f, 1.65f, "S", "W07", 1, false, "");
        Rack("Y02", 45.18f, 1.65f, "S", "W07", 1, false, "");
        Rack("Y03", 46.81f, 1.65f, "S", "W07", 1, false, "");
        Rack("Y04", 48.44f, 1.65f, "S", "W07", 1, false, "");
        Rack("Z01", 43.55f, -4.4f, "S", "W06", 2, false, "");
        Rack("Z02", 45.18f, -4.4f, "S", "W06", 2, false, "");
        Rack("Z03", 46.81f, -4.4f, "S", "W06", 2, false, "");
        Rack("Z04", 48.44f, -4.4f, "S", "W06", 2, false, "");
        Rack("Z05", 44.33f, -7.74f, "N", "W06", 2, true, "");
        Rack("Z06", 49.2f, -7.74f, "N", "W06", 2, false, "");
        Rack("I01", 34.55f, -4.4f, "S", "W02", 3, true, "23 314 1 21 49 5 316 315 318 48");
        Rack("I02", 36.18f, -4.4f, "S", "W02", 3, true, "4 9 12 53 317 28 191 212 196 201");
        Rack("I03", 37.81f, -4.4f, "S", "W02", 3, true, "7 19 27 25 24 41 39 38 6 3");
        Rack("I04", 39.44f, -4.4f, "S", "W02", 3, true, "33 34 43 45 44 200 205 206 194 35");
        Rack("I05", 35.1f, -7.74f, "N", "W02", 3, true, "333 334 335 336 337 338");
        Rack("I06", 40.0f, -7.74f, "N", "W02", 3, false, "");
        Rack("M01", 45.95f, 18.8f, "S", "D04", 4, true, "M29 M17 M18 M19 M20 M21 M22 M23 M0 M1");
        Rack("M02", 45.95f, 23.3f, "N", "D04", 4, true, "M2 M3 M4 M5 M6 M8 M7 M9 M10 M11");
        Rack("M03", 45.95f, 30.9f, "S", "D04", 4, true, "M12 M13 M14 M15 M16 M24 M25 M26 M28 M27");
        Rack("M04", 45.95f, 35.7f, "N", "D04", 4, true, "M30 M31 M32 M33 M34 M35 M36 M37 M38 M39");
        Rack("M05", 45.95f, 42.85f, "S", "D04", 4, true, "M40 M41 M42 M43 M44");
        Rack("V01", 49.0f, 18.8f, "S", "D04", 4, false, "");
        Rack("V02", 49.0f, 30.9f, "S", "D04", 4, false, "");
        Rack("V03", 49.0f, 42.85f, "S", "D04", 4, false, "");
    }
}
