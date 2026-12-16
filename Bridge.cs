// Link between the in-game mod and the GarageMenu.exe window.
// They talk through small files in %TEMP%\GarageModMenu.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.IO;
using System.Text;
using PaintIn3D;
using SimplePartLoader;
using SimplePartLoader.Utils;
using UnityEngine;

namespace GarageMenu
{
    public partial class MenuBehaviour
    {
        private string folder;
        private float nextPoll;
        private bool listsSent;
        private bool frozen;
        private float frozenAmount;
        private readonly List<Entry> engines = new List<Entry>();
        private string reply = "Connected.";
        private int replyNumber;

        private void Awake()
        {
            // Keep running while you're clicking in the other window.
            Application.runInBackground = true;
            folder = Path.Combine(Path.GetTempPath(), "GarageModMenu");
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "*.cmd")) File.Delete(old);
        }

        private void LateUpdate()
        {
            if (frozen) tools.money = frozenAmount;
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 0.25f;

            try
            {
                if (GameObject.Find("Player") == null) return;
                if (!listsSent) SendLists();

                string[] files = Directory.GetFiles(folder, "*.cmd");
                Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files)
                {
                    string command = File.ReadAllText(file);
                    File.Delete(file);
                    try { reply = Handle(command.Split('\t')); }
                    catch (Exception ex)
                    {
                        reply = "Failed: " + ex.Message.Replace('\n', ' ').Replace('\r', ' ');
                        Debug.LogError("[GarageModMenu] " + ex);
                    }
                    replyNumber++;
                }

                File.WriteAllText(Path.Combine(folder, "state.txt"),
                    tools.money.ToString("F0", CultureInfo.InvariantCulture) + "\n" + replyNumber + "\n" + reply);
            }
            catch (IOException) { } // the window was reading the file; try again next time
        }

        private void SendLists()
        {
            Refresh();
            if (cars.Count == 0 || parts.Count == 0) return;
            WriteList("cars.txt", cars);
            WriteList("parts.txt", parts);
            engines.Clear();
            foreach (Entry e in parts) if (IsEngineBlock(e.Prefab)) engines.Add(e);
            WriteList("engines.txt", engines);
            listsSent = true;
        }

        private void WriteList(string file, List<Entry> entries)
        {
            StringBuilder text = new StringBuilder();
            foreach (Entry e in entries)
                text.Append(e.Prefab.name).Append('\t').Append(e.Label.Replace('\t', ' ').Replace('\n', ' ')).Append('\n');
            File.WriteAllText(Path.Combine(folder, file), text.ToString());
        }

        private static Entry FindEntry(List<Entry> entries, string prefabName)
        {
            foreach (Entry e in entries)
                if (e.Prefab != null && e.Prefab.name == prefabName) return e;
            throw new Exception("Not found: " + prefabName);
        }

        private static float Number(string text)
        {
            return float.Parse(text, CultureInfo.InvariantCulture);
        }

        private string Handle(string[] c)
        {
            switch (c[0])
            {
                case "add":
                    tools.money += Number(c[1]);
                    if (frozen) frozenAmount = tools.money;
                    ModUtils.PlayCashSound();
                    return "Money added.";
                case "set":
                    tools.money = Number(c[1]);
                    if (frozen) frozenAmount = tools.money;
                    return "Money set.";
                case "freeze":
                    frozen = c[1] == "1";
                    frozenAmount = tools.money;
                    return frozen ? "Money frozen." : "Money unfrozen.";
                case "car":
                    Entry car = FindEntry(cars, c[1]);
                    SpawnCar(car);
                    return "Spawned " + car.Label;
                case "part":
                    Entry part = FindEntry(parts, c[1]);
                    quantity = Mathf.Clamp(int.Parse(c[2]), 1, 10);
                    SpawnPart(part);
                    return "Spawned " + quantity + " x " + part.Label;
                case "engine":
                    Entry block = FindEntry(engines, c[1]);
                    return BuildEngine(block.Prefab, c[2] == "1", block.Label);
                case "save": return SaveSpot(int.Parse(c[1]));
                case "go": return GoSpot(int.Parse(c[1]));
            }

            MainCarProperties target = TargetCar();
            if (target == null) return "No car found.";
            if (c[0] == "restore") return RestoreCar(target);
            if (c[0] == "paint_ext") return PaintCar(target, c[1], false);
            if (c[0] == "paint_factory") return SetFactoryColor(target, c[1], false);
            if (c[0] == "factory_report") return FactoryReport(target);
            if (c[0] == "report") return CarReport(target);
            if (c[0] == "tighten")
                return "Tightened " + TightenAll(target.gameObject) + " bolts and welds on " + target.name;

            if (ModUtils.GetPlayerCurrentCar() != null) return "Get out of the car first.";
            if (c[0] == "flip") return FlipCar(target);
            if (c[0] == "bring") return BringCar(target);
            if (c[0] == "delete")
            {
                string deleted = target.name;
                UnityEngine.Object.Destroy(target.gameObject);
                return "Deleted " + deleted;
            }
            return "Unknown command.";
        }

        // Every base game engine block, by name.
        private static bool IsEngineBlock(GameObject prefab)
        {
            if (prefab == null || IsModPart(prefab)) return false;
            CarProperties props = prefab.GetComponent<CarProperties>();
            string a = prefab.name.ToLower();
            string b = props != null && props.PrefabName != null ? props.PrefabName.ToLower() : "";
            return a.Contains("cylinderblock") || b.Contains("cylinderblock");
        }

        // "Buys" a whole engine: the block plus every part it needs, spawned loose in front of you.
        // The part list is worked out by building a throwaway copy of the engine high up in the air,
        // using the cheapest buyable part for each mounting point (stock) or the priciest (maxed).
        private string BuildEngine(GameObject block, bool max, string label)
        {
            Refresh();
            DecideShopFilter();
            GameObject temp = (GameObject)UnityEngine.Object.Instantiate(block, InFront(2.5f, 80f), Quaternion.identity);
            temp.name = block.name;
            StartCoroutine(BuyEngineParts(temp, block, max, (max ? "Maxed " : "Stock ") + label));
            return "Working out the parts for " + label + "...";
        }

        private IEnumerator BuyEngineParts(GameObject temp, GameObject block, bool max, string label)
        {
            yield return null;
            yield return null;
            if (temp == null)
            {
                reply = "Failed: couldn't work out the parts for " + label;
                replyNumber++;
                yield break;
            }

            // Fit parts onto the throwaway engine, round by round, and note each one used.
            List<GameObject> needed = new List<GameObject>();
            StringBuilder log = new StringBuilder();
            bool again = true;
            for (int pass = 0; again && pass < 30 && needed.Count < 500; pass++)
            {
                again = false;
                foreach (transparents socket in temp.GetComponentsInChildren<transparents>(true))
                {
                    if (socket.name == "Hook" || socket.GetComponent<MeshFilter>() == null) continue;
                    if (socket.transform.parent != null && socket.name == socket.transform.parent.name) continue;
                    if (!IsEmpty(socket)) continue;

                    GameObject part = BestPart(socket.name, socket.Type, max);
                    log.AppendLine("round " + (pass + 1) + " | " + socket.name + " | part=" + (part == null ? "none" : part.name));
                    if (part == null) continue;

                    CarBuilding.CopyPartIntoTransform(part, socket.transform);
                    needed.Add(part);
                    again = true;
                }
            }
            UnityEngine.Object.Destroy(temp);

            // Spawn the block and every part in a grid in front of the player, a few per frame.
            List<GameObject> all = new List<GameObject>();
            all.Add(block);
            all.AddRange(needed);
            if (partSpawnSpot == null) partSpawnSpot = new GameObject("GarageModMenu_PartSpawn");

            int spawned = 0;
            float value = 0f;
            for (int i = 0; i < all.Count; i++)
            {
                Partinfo info = all[i].GetComponent<Partinfo>();
                if (info == null) continue;
                partSpawnSpot.transform.position = GridSpot(i);
                tools.SpawnSpot = partSpawnSpot;
                info.SpawnThis();
                spawned++;
                value += info.price;
                if (i % 4 == 3) yield return null;
            }

            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "engine_report.txt");
                File.WriteAllText(path, label + "\r\n" + log);
            }
            catch (Exception) { }

            reply = label + ": spawned " + spawned + " parts (block + " + needed.Count + "), worth $"
                + value.ToString("N0", CultureInfo.InvariantCulture) + ".";
            replyNumber++;
        }

        // Spot number k in a grid of 8 across, starting in front of the player.
        private static Vector3 GridSpot(int k)
        {
            Transform player = GameObject.Find("Player").transform;
            Vector3 forward = Camera.main != null ? Camera.main.transform.forward : player.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            int col = k % 8;
            int row = k / 8;
            return player.position + forward * (2.5f + row * 0.6f) + right * ((col - 3.5f) * 0.6f) + Vector3.up * 0.8f;
        }

        // ModUtils tags every part that a mod added.
        private static bool IsModPart(GameObject part)
        {
            return part.GetComponent<SPL_Part>() != null;
        }

        private static bool IsEmpty(transparents socket)
        {
            foreach (Transform child in socket.GetComponentsInChildren<Transform>(true))
            {
                if (child == socket.transform || child.GetComponent<CarProperties>() == null) continue;
                string childName = child.name.ToLower();
                if (!childName.Contains("pivot") && !childName.Contains("wheelcont")) return false;
            }
            return true;
        }

        private bool useShopFilter;
        private static FieldInfo[] shopFields;

        // True/false fields on Partinfo that look like "sold in the shop".
        private static FieldInfo[] ShopFields()
        {
            if (shopFields != null) return shopFields;
            List<FieldInfo> found = new List<FieldInfo>();
            string[] words = { "shop", "store", "buy", "sale", "sell", "purchas", "avail" };
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo f in typeof(Partinfo).GetFields(flags))
            {
                if (f.FieldType != typeof(bool)) continue;
                string n = f.Name.ToLower();
                foreach (string w in words) if (n.Contains(w)) { found.Add(f); break; }
            }
            shopFields = found.ToArray();
            return shopFields;
        }

        private static bool FlaggedForSale(Partinfo info)
        {
            foreach (FieldInfo f in ShopFields())
                if ((bool)f.GetValue(info)) return true;
            return false;
        }

        // The shop filter is only used if at least one part is flagged for sale, so a flag that
        // means something else can't empty the whole list.
        private void DecideShopFilter()
        {
            useShopFilter = false;
            if (ShopFields().Length == 0) return;
            foreach (Entry e in parts)
            {
                Partinfo info = e.Prefab.GetComponent<Partinfo>();
                if (info != null && FlaggedForSale(info)) { useShopFilter = true; return; }
            }
        }

        // Only parts you can buy: they have a price, and are flagged for sale when the game says so.
        private bool Buyable(Partinfo info)
        {
            if (info.price <= 0f) return false;
            return !useShopFilter || FlaggedForSale(info);
        }

        // "Piston 2", "Piston2(Clone)" and "piston" all count as the same name.
        private static string Plain(string name)
        {
            if (name == null) return "";
            string text = name.Replace("(Clone)", "").Replace(" ", "").ToLower();
            return text.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_');
        }

        // Cheapest matching part when max is false, priciest when true. Tries an exact name and
        // type match first, then looser matches so a part isn't missed over a numbered name.
        private GameObject BestPart(string socketName, int type, bool max)
        {
            for (int level = 0; level < 4; level++)
            {
                GameObject best = null;
                float bestPrice = 0f;
                foreach (Entry e in parts)
                {
                    if (IsModPart(e.Prefab)) continue;
                    Partinfo info = e.Prefab.GetComponent<Partinfo>();
                    CarProperties props = e.Prefab.GetComponent<CarProperties>();
                    if (info == null || props == null || !Buyable(info)) continue;

                    bool sameType = props.Type == type;
                    bool exact = e.Prefab.name == socketName || info.RenamedPrefab == socketName;
                    bool loose = Plain(e.Prefab.name) == Plain(socketName) || Plain(info.RenamedPrefab) == Plain(socketName);
                    bool ok = level == 0 ? exact && sameType
                        : level == 1 ? loose && sameType
                        : level == 2 ? exact
                        : loose;
                    if (!ok) continue;
                    if (best == null || (max ? info.price > bestPrice : info.price < bestPrice))
                    {
                        best = e.Prefab;
                        bestPrice = info.price;
                    }
                }
                if (best != null) return best;
            }
            return null;
        }

        // Marks every bolt, nut and weld under this object as done up.
        private static int TightenAll(GameObject root)
        {
            int count = 0;
            foreach (HexNut nut in root.GetComponentsInChildren<HexNut>(true)) { nut.tight = true; count++; }
            foreach (BoltNut nut in root.GetComponentsInChildren<BoltNut>(true)) { nut.tight = true; count++; }
            foreach (FlatNut nut in root.GetComponentsInChildren<FlatNut>(true)) { nut.tight = true; count++; }
            foreach (WeldCut weld in root.GetComponentsInChildren<WeldCut>(true)) { weld.welded = true; count++; }
            return count;
        }

        private static readonly string[] CabinWords =
            { "seat", "dash", "doorpanel", "doorcard", "doortrim", "innerpanel", "glovebox" };

        // Dash, door panels and seats, found by name. Spaces are ignored ("Door Panel").
        private static bool IsCabinPart(CarProperties part)
        {
            string text = (part.name + "|" + part.PartName).ToLower().Replace(" ", "");
            foreach (string word in CabinWords)
                if (text.Contains(word)) return true;
            return false;
        }

        // The meshes belonging to this part itself, not to bolts or parts fitted on it.
        private static List<Renderer> OwnRenderers(CarProperties part)
        {
            List<Renderer> own = new List<Renderer>();
            foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>())
                if (renderer.GetComponentInParent<CarProperties>() == part) own.Add(renderer);
            return own;
        }

        private static bool PaintLayer(CarProperties part, Color color)
        {
            bool painted = false;
            if (!part.Paintable) return false;
            foreach (P3dPaintableTexture layer in part.GetComponents<P3dPaintableTexture>())
            {
                if (layer.Slot.Name != "_L2ColorMap") continue;
                layer.Color = color;
                layer.Clear(null, color); // repaint the whole color layer
                painted = true;
            }
            return painted;
        }

        // Sets every color setting the material's shader has, except glow and shine.
        private static bool TintMaterial(Material material, Color color)
        {
            if (material.name.ToLower().Contains("chrome")) return false;

            bool changed = false;
            Shader shader = material.shader;
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                if (shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
                string property = shader.GetPropertyName(i);
                string lower = property.ToLower();
                if (lower.Contains("emis") || lower.Contains("spec")) continue;
                material.SetColor(property, color);
                changed = true;
            }
            return changed;
        }

        private static bool LooksLikeInteriorRefresh(MethodInfo m)
        {
            string n = m.Name.ToLower();
            if (m.IsSpecialName || m.IsGenericMethod || m.GetParameters().Length != 0) return false;
            if (!n.Contains("interior")) return false;
            if (!n.Contains("color") && !n.Contains("colour") && !n.Contains("paint")) return false;
            string[] bad = { "save", "delete", "destroy", "remove", "clear", "reset", "get" };
            foreach (string word in bad) if (n.Contains(word)) return false;
            return true;
        }

        // Asks the game to re-apply the interior color, using any no-argument method on the car
        // (or its interior parts) named like "...Interior...Color/Paint...". Returns what it ran.
        private static string RefreshInterior(MainCarProperties car)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            List<Component> targets = new List<Component>();
            targets.Add(car);
            foreach (CarProperties part in car.GetComponentsInChildren<CarProperties>())
                if (part.Interior) targets.Add(part);

            List<string> ran = new List<string>();
            foreach (Component target in targets)
            {
                foreach (MethodInfo method in target.GetType().GetMethods(flags))
                {
                    if (!LooksLikeInteriorRefresh(method)) continue;
                    try
                    {
                        method.Invoke(target, null);
                        if (!ran.Contains(method.Name)) ran.Add(method.Name);
                    }
                    catch (Exception) { }
                }
            }
            return string.Join(", ", ran.ToArray());
        }

        private string PaintCar(MainCarProperties car, string hex, bool interior)
        {
            Color color;
            if (!ColorUtility.TryParseHtmlString("#" + hex, out color)) return "Bad color.";
            if (!interior) car.Color = color;

            int count = 0;
            foreach (CarProperties part in car.GetComponentsInChildren<CarProperties>())
            {
                bool painted = false;
                if (!interior)
                {
                    if (!part.Interior) painted = PaintLayer(part, color);
                }
                else if (part.Interior || IsCabinPart(part))
                {
                    painted = PaintLayer(part, color); // real paint on the color layer, no tinting
                }
                if (painted) count++;
            }
            string refreshed = "";
            if (interior)
            {
                SetFactoryColor(car, hex, true); // store it as the car's interior color
                refreshed = RefreshInterior(car); // and let the game re-apply it
            }
            string result = (interior ? "Recolored " : "Painted ") + count + (interior ? " interior" : " exterior") + " parts on " + car.name;
            if (refreshed.Length > 0) result += " (game refresh: " + refreshed + ")";
            if (count == 0 && refreshed.Length == 0) result += ". Nothing matched, so save the car report and send it to me.";
            return result;
        }

        // Looks for the ORIGINAL color setting, not the current one: any color or code field
        // named like original/factory/default/stock/base/initial/code. Plain "Color" is skipped.
        private static bool IsFactoryField(string name)
        {
            string n = name.ToLower();
            if (n.Contains("<")) n = n.Replace("<", "").Replace(">k__backingfield", "");
            if (n == "color" || n == "colour") return false;
            bool colorish = n.Contains("color") || n.Contains("colour") || n.Contains("paint");
            if (!colorish) return false;
            string[] words = { "orig", "factory", "default", "stock", "base", "initial", "start", "code" };
            foreach (string w in words) if (n.Contains(w)) return true;
            return false;
        }

        private static string HexText(Color color, string current)
        {
            string hex = ((int)(color.r * 255f + 0.5f)).ToString("X2")
                + ((int)(color.g * 255f + 0.5f)).ToString("X2")
                + ((int)(color.b * 255f + 0.5f)).ToString("X2");
            return !string.IsNullOrEmpty(current) && current.StartsWith("#") ? "#" + hex : hex;
        }

        // Writes the color into one object's original color fields. Returns the names it changed.
        private static void SetFactoryFields(object target, Color color, List<string> changed)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo f in target.GetType().GetFields(flags))
            {
                if (!IsFactoryField(f.Name) || f.IsInitOnly) continue;
                if (f.FieldType == typeof(Color)) f.SetValue(target, color);
                else if (f.FieldType == typeof(Color32)) f.SetValue(target, (Color32)color);
                else if (f.FieldType == typeof(string)) f.SetValue(target, HexText(color, (string)f.GetValue(target)));
                else continue;
                changed.Add(f.Name);
            }
            foreach (PropertyInfo p in target.GetType().GetProperties(flags))
            {
                if (!IsFactoryField(p.Name) || !p.CanWrite || !p.CanRead || p.GetIndexParameters().Length > 0) continue;
                if (p.PropertyType == typeof(Color)) p.SetValue(target, color, null);
                else if (p.PropertyType == typeof(Color32)) p.SetValue(target, (Color32)color, null);
                else if (p.PropertyType == typeof(string)) p.SetValue(target, HexText(color, (string)p.GetValue(target, null)), null);
                else continue;
                changed.Add(p.Name);
            }
        }

        // Sets one of the car's stored original colors: OriginalColor (exterior) or
        // OriginalInteriorColor (interior). The other one is left alone.
        private string SetFactoryColor(MainCarProperties car, string hex, bool interior)
        {
            Color color;
            if (!ColorUtility.TryParseHtmlString("#" + hex, out color)) return "Bad color.";
            string name = interior ? "OriginalInteriorColor" : "OriginalColor";
            FieldInfo field = typeof(MainCarProperties).GetField(name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null) return name + " field not found.";

            if (field.FieldType == typeof(string))
            {
                string current = (string)field.GetValue(car);
                field.SetValue(car, HexText(color, current)); // same style as before: with or without #
            }
            else if (field.FieldType == typeof(Color32)) field.SetValue(car, (Color32)color);
            else field.SetValue(car, color);
            return (interior ? "Interior" : "Exterior") + " factory color of " + car.name + " is now #" + hex.ToUpper();
        }

        // Lists every color-related field on the car and its first parts, with values.
        private string FactoryReport(MainCarProperties car)
        {
            StringBuilder text = new StringBuilder();
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            List<object> targets = new List<object>();
            targets.Add(car);
            int shown = 0;
            foreach (CarProperties part in car.GetComponentsInChildren<CarProperties>())
                if (shown++ < 5) targets.Add(part);
            foreach (object t in targets)
            {
                text.AppendLine("== " + t.GetType().Name + " " + ((Component)t).name);
                foreach (FieldInfo f in t.GetType().GetFields(flags))
                {
                    string n = f.Name.ToLower();
                    if (!n.Contains("color") && !n.Contains("colour") && !n.Contains("paint") && !n.Contains("code")) continue;
                    object v = null;
                    try { v = f.GetValue(t); } catch (Exception) { }
                    text.AppendLine(f.FieldType.Name + " " + f.Name + " = " + v);
                }
                foreach (PropertyInfo p in t.GetType().GetProperties(flags))
                {
                    string n = p.Name.ToLower();
                    if (!n.Contains("color") && !n.Contains("colour") && !n.Contains("paint") && !n.Contains("code")) continue;
                    if (!p.CanRead || p.GetIndexParameters().Length > 0) continue;
                    object v = null;
                    try { v = p.GetValue(t, null); } catch (Exception) { }
                    text.AppendLine("property " + p.PropertyType.Name + " " + p.Name + " = " + v);
                }
            }
            text.AppendLine();
            text.AppendLine("== Methods named like color/paint/interior");
            BindingFlags declared = flags | BindingFlags.DeclaredOnly;
            List<string> seenMethods = new List<string>();
            foreach (object t in targets)
            {
                foreach (MethodInfo m in t.GetType().GetMethods(declared))
                {
                    string n = m.Name.ToLower();
                    if (m.IsSpecialName) continue;
                    if (!n.Contains("color") && !n.Contains("colour") && !n.Contains("paint") && !n.Contains("interior")) continue;
                    string line = t.GetType().Name + "." + m.Name + "(" + m.GetParameters().Length + " args)";
                    if (!seenMethods.Contains(line)) { seenMethods.Add(line); text.AppendLine(line); }
                }
            }
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "factory_report.txt");
            File.WriteAllText(path, text.ToString());
            return "Saved factory_report.txt to your Desktop.";
        }

        // Writes what each part is made of, to track down ones that won't recolor.
        private string CarReport(MainCarProperties car)
        {
            StringBuilder text = new StringBuilder();
            foreach (CarProperties part in car.GetComponentsInChildren<CarProperties>())
            {
                List<Renderer> renderers = OwnRenderers(part);
                if (renderers.Count == 0) continue;
                text.Append(part.name + " | " + part.PartName + " | interior=" + part.Interior
                    + " paintable=" + part.Paintable);
                foreach (Renderer renderer in renderers)
                {
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material == null) continue;
                        Shader shader = material.shader;
                        text.Append(" | " + material.name + " [" + shader.name + "]");
                        for (int i = 0; i < shader.GetPropertyCount(); i++)
                        {
                            UnityEngine.Rendering.ShaderPropertyType type = shader.GetPropertyType(i);
                            if (type == UnityEngine.Rendering.ShaderPropertyType.Color
                                || type == UnityEngine.Rendering.ShaderPropertyType.Texture)
                                text.Append(" " + shader.GetPropertyName(i));
                        }
                    }
                }
                text.AppendLine();
            }
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "car_report.txt");
            File.WriteAllText(path, text.ToString());
            return "Saved car_report.txt to your Desktop.";
        }

        private string RestoreCar(MainCarProperties car)
        {
            int count = 0;
            foreach (CarProperties part in car.GetComponentsInChildren<CarProperties>())
            {
                part.Condition = 1f;
                part.PartIsOld = false;
                if (part.Tire) part.TirePressure = 2f;
                count++;
            }
            return "Restored " + count + " parts on " + car.name;
        }

        private string FlipCar(MainCarProperties car)
        {
            Vector3 position = car.transform.position + Vector3.up * 1.5f;
            MoveCar(car, position, Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f));
            return "Flipped " + car.name;
        }

        private string BringCar(MainCarProperties car)
        {
            MoveCar(car, InFront(7f, 1.5f), car.transform.rotation);
            return "Moved " + car.name;
        }

        private string SaveSpot(int i)
        {
            if (ModUtils.GetPlayerCurrentCar() != null) return "Get out of the car first.";
            slots[i] = ModUtils.UnshiftCoords(GameObject.Find("Player").transform.position);
            slotUsed[i] = true;
            return "Saved spot " + (i + 1);
        }

        private string GoSpot(int i)
        {
            if (ModUtils.GetPlayerCurrentCar() != null) return "Get out of the car first.";
            if (!slotUsed[i]) return "Spot " + (i + 1) + " is empty.";
            GameObject.Find("Player").transform.position = ModUtils.ShiftCoords(slots[i]) + Vector3.up * 0.3f;
            return "Teleported.";
        }
    }
}
