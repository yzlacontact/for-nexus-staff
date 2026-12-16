// My Garage mod menu: money, cars, parts, car tools and teleports. Built for the game's mod loader + ModUtils.
// C# 5 only, so the compiler that ships with Windows can build it (see build.bat).
using System;
using System.Collections.Generic;
using SimplePartLoader;
using UnityEngine;

namespace GarageMenu
{
    public class GarageMenuMod : Mod
    {
        public override string ID { get { return "GarageModMenu"; } }
        public override string Name { get { return "Kronzie for My Garage"; } }
        public override string Author { get { return "You"; } }
        public override string Version { get { return "2.0.0"; } }

        internal static Keybind MenuKey;
        private GameObject host;

        public GarageMenuMod()
        {
            // Registering with ModUtils lets players rebind the key in the ModUtils menu.
            ModInstance mi = ModUtils.RegisterMod(this);
            if (mi != null)
            {
                mi.AddLabelToUI("Open or close the mod menu.");
                MenuKey = mi.AddKeybindToUI("GarageModMenu_Open", KeyCode.F7);
            }
        }

        public override void OnLoad()
        {
            if (host != null) UnityEngine.Object.Destroy(host);
            host = new GameObject("GarageModMenu");
            host.AddComponent<MenuBehaviour>();
        }
    }

    internal class Entry
    {
        public string Label;
        public GameObject Prefab;
    }

    public partial class MenuBehaviour : MonoBehaviour
    {
        private bool open;
        private int tab;
        private Rect window = new Rect(40f, 40f, 460f, 560f);
        private Vector2 scroll;
        private string amount = "10000";
        private string search = "";
        private string status = "";
        private int quantity = 1;
        private const int MaxShown = 100;

        private readonly List<Entry> cars = new List<Entry>();
        private readonly List<Entry> parts = new List<Entry>();
        private GameObject partSpawnSpot;
        private FirstPersonAIO controller;
        private MainCarProperties deletePending;
        private readonly Vector3[] slots = new Vector3[3];
        private readonly bool[] slotUsed = new bool[3];

        private void Update()
        {
            bool pressed = GarageMenuMod.MenuKey != null
                ? GarageMenuMod.MenuKey.WasPressed()
                : Input.GetKeyDown(KeyCode.F7);

            if (pressed) SetOpen(!open);
            else if (open && Input.GetKeyDown(KeyCode.Escape)) SetOpen(false);
        }

        private void SetOpen(bool value)
        {
            GameObject player = GameObject.Find("Player");
            if (player == null) return;
            if (controller == null) controller = player.GetComponent<FirstPersonAIO>();

            open = value;
            if (open)
            {
                Refresh();
                if (controller != null) controller.ControllerPause();
            }
            else if (controller != null) controller.ControllerUnPause();
        }

        // Re-read the game's lists on every open so parts and cars added by
        // other ModUtils mods show up too.
        private void Refresh()
        {
            cars.Clear();
            parts.Clear();

            GameObject carsParent = GameObject.Find("CarsParent");
            if (carsParent != null)
            {
                foreach (GameObject go in carsParent.GetComponent<CarList>().Cars)
                {
                    if (go == null || go.GetComponent<MainCarProperties>() == null) continue;
                    Entry e = new Entry();
                    e.Label = go.name;
                    e.Prefab = go;
                    cars.Add(e);
                }
            }

            GameObject partsParent = GameObject.Find("PartsParent");
            if (partsParent != null)
            {
                Dictionary<GameObject, bool> seen = new Dictionary<GameObject, bool>();
                foreach (GameObject go in partsParent.GetComponent<JunkPartsList>().Parts)
                {
                    if (go == null || seen.ContainsKey(go) || go.GetComponent<Partinfo>() == null) continue;
                    seen[go] = true;

                    CarProperties props = go.GetComponent<CarProperties>();
                    Entry e = new Entry();
                    e.Label = props != null && !string.IsNullOrEmpty(props.PartName)
                        ? props.PartName + "  [" + go.name + "]"
                        : go.name;
                    e.Prefab = go;
                    parts.Add(e);
                }
            }

            cars.Sort(Compare);
            parts.Sort(Compare);
        }

        private static int Compare(Entry a, Entry b)
        {
            return string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase);
        }

        private void OnGUI()
        {
            if (!open) return;
            window = GUILayout.Window(918273, window, DrawWindow, "Kronzie for My Garage");
        }

        private void DrawWindow(int id)
        {
            int newTab = GUILayout.Toolbar(tab, new string[] { "Money", "Cars", "Parts", "Car tools", "Teleport" });
            if (newTab != tab)
            {
                tab = newTab;
                search = "";
                scroll = Vector2.zero;
                status = "";
                deletePending = null;
            }

            GUILayout.Space(8f);
            if (tab == 0) DrawMoney();
            else if (tab == 1) DrawList(cars, SpawnCar);
            else if (tab == 2) DrawParts();
            else if (tab == 3) DrawCarTools();
            else DrawTeleport();

            GUILayout.FlexibleSpace();
            GUILayout.Label(status);
            GUI.DragWindow();
        }

        private void DrawMoney()
        {
            GUILayout.Label("Current money: $" + tools.money.ToString("N0"));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1,000")) AddMoney(1000f);
            if (GUILayout.Button("+10,000")) AddMoney(10000f);
            if (GUILayout.Button("+100,000")) AddMoney(100000f);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.Label("Custom amount:");
            amount = GUILayout.TextField(amount, 9);

            GUILayout.BeginHorizontal();
            float value;
            bool valid = float.TryParse(amount, out value) && value >= 0f;
            if (GUILayout.Button("Add") && valid) AddMoney(value);
            if (GUILayout.Button("Set to") && valid)
            {
                tools.money = value;
                status = "Money set.";
            }
            GUILayout.EndHorizontal();
        }

        private void AddMoney(float value)
        {
            tools.money += value;
            ModUtils.PlayCashSound();
            status = "Added $" + value.ToString("N0");
        }

        private void DrawParts()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Quantity: " + quantity, GUILayout.Width(100f));
            if (GUILayout.Button("1")) quantity = 1;
            if (GUILayout.Button("2")) quantity = 2;
            if (GUILayout.Button("4")) quantity = 4;
            GUILayout.EndHorizontal();

            DrawList(parts, SpawnPart);
        }

        private void DrawList(List<Entry> entries, Action<Entry> spawn)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Search:", GUILayout.Width(60f));
            search = GUILayout.TextField(search, 40);
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(380f));
            int matches = 0;
            foreach (Entry e in entries)
            {
                if (search.Length > 0 && e.Label.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                matches++;
                if (matches > MaxShown) continue;
                if (GUILayout.Button(e.Label)) Run(spawn, e);
            }
            GUILayout.EndScrollView();

            GUILayout.Label(matches > MaxShown
                ? "Showing " + MaxShown + " of " + matches + ". Search to narrow down."
                : matches + " found");
        }

        private void Run(Action<Entry> spawn, Entry e)
        {
            try
            {
                spawn(e);
                status = "Spawned " + e.Label;
            }
            catch (Exception ex)
            {
                status = "Failed: " + ex.Message;
                Debug.LogError("[GarageModMenu] " + ex);
            }
        }

        // The car you're sitting in, otherwise the closest one in the world.
        private static MainCarProperties TargetCar()
        {
            MainCarProperties current = ModUtils.GetPlayerCurrentCar();
            if (current != null) return current;

            GameObject player = GameObject.Find("Player");
            if (player == null) return null;

            MainCarProperties best = null;
            float bestDistance = float.MaxValue;
            foreach (MainCarProperties car in UnityEngine.Object.FindObjectsOfType<MainCarProperties>())
            {
                float d = Vector3.Distance(player.transform.position, car.transform.position);
                if (d < bestDistance)
                {
                    best = car;
                    bestDistance = d;
                }
            }
            return best;
        }

        private void DrawCarTools()
        {
            MainCarProperties car = TargetCar();
            if (car == null)
            {
                GUILayout.Label("No car found.");
                return;
            }
            bool sitting = ModUtils.GetPlayerCurrentCar() != null;
            GUILayout.Label("Target: " + car.name);

            if (GUILayout.Button("Restore part condition to 100%")) status = RestoreCar(car);

            GUI.enabled = !sitting;
            if (GUILayout.Button("Flip upright")) status = FlipCar(car);
            if (GUILayout.Button("Bring to me")) status = BringCar(car);
            if (GUILayout.Button(deletePending == car ? "Click again to DELETE " + car.name : "Delete car"))
            {
                if (deletePending == car)
                {
                    UnityEngine.Object.Destroy(car.gameObject);
                    deletePending = null;
                    status = "Car deleted.";
                }
                else deletePending = car;
            }
            GUI.enabled = true;
            if (sitting) GUILayout.Label("Get out of the car to flip, move or delete it.");
        }

        private static void MoveCar(MainCarProperties car, Vector3 position, Quaternion rotation)
        {
            Rigidbody body = car.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            car.transform.position = position;
            car.transform.rotation = rotation;
        }

        // Positions last until you leave the save.
        private void DrawTeleport()
        {
            GameObject player = GameObject.Find("Player");
            if (player == null) return;

            bool sitting = ModUtils.GetPlayerCurrentCar() != null;
            GUI.enabled = !sitting;
            for (int i = 0; i < slots.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Spot " + (i + 1) + (slotUsed[i] ? " (saved)" : " (empty)"), GUILayout.Width(140f));
                if (GUILayout.Button("Save here")) status = SaveSpot(i);
                if (GUILayout.Button("Go")) status = GoSpot(i);
                GUILayout.EndHorizontal();
            }
            GUI.enabled = true;
            if (sitting) GUILayout.Label("Get out of the car to teleport.");
        }

        // A point in front of the player, flattened so looking down doesn't bury the object.
        private static Vector3 InFront(float distance, float height)
        {
            Transform player = GameObject.Find("Player").transform;
            Vector3 forward = Camera.main != null ? Camera.main.transform.forward : player.forward;
            forward.y = 0f;
            return player.position + forward.normalized * distance + Vector3.up * height;
        }

        private void SpawnCar(Entry e)
        {
            Vector3 position = InFront(7f, 1.5f);
            GameObject car = (GameObject)UnityEngine.Object.Instantiate(e.Prefab, position, Quaternion.identity);
            car.name = e.Prefab.name;

            MainCarProperties mcp = car.GetComponent<MainCarProperties>();
            mcp.SpawnPoint = position;
            mcp.CreatingStock(0);
        }

        private void SpawnPart(Entry e)
        {
            if (partSpawnSpot == null) partSpawnSpot = new GameObject("GarageModMenu_PartSpawn");

            Partinfo info = e.Prefab.GetComponent<Partinfo>();
            for (int i = 0; i < quantity; i++)
            {
                partSpawnSpot.transform.position = InFront(1.5f, 0.8f + i * 0.4f);
                tools.SpawnSpot = partSpawnSpot;
                info.SpawnThis();
            }
        }
    }
}
