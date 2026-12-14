using UnityEngine;

namespace Podz
{
    // The display fills the north wall without placing obstacles on the stair or its approach.
    internal sealed class TavernMerchant : MonoBehaviour
    {
        const float TalkReach = 2.6f;
        const string Greeting = "Хо-хо!";
        const float LaughSeconds = .82f;
        TavernMerchantShop _shop;
        Transform _eyesOpen, _eyesLaugh, _prompt, _caption;
        TavernMerchantMotion _motion;
        Pressable _talk;
        AudioSource _voice;
        TextMesh _key, _captionLine;
        Renderer _captionBack;
        bool _promptXr, _speaking;
        float _greetingStart, _opensAt;

        internal static void Build(Transform hall)
        {
            var portrait = Asset("HallMerchant");
            var counter = Asset("HallMerchantLongCounter");
            var shelf = Asset("HallMerchantShelf");
            if (!portrait || !counter || !shelf)
            {
                Debug.LogWarning("[Tavern] Merchant assets missing; leaving the alcove clear.", hall);
                return;
            }

            var root = new GameObject("TavernMerchant").transform;
            root.SetParent(hall, false);
            root.SetLocalPositionAndRotation(new Vector3(7.55f, 0, 7.67f), Quaternion.Euler(0, 180, 0));

            // One counter runs from world x=6.91 to the east wall at x=11.
            // The lifted leaf belongs to the model; no hinge component, input or animation.
            var salesCounter = Model(root, counter, "MerchantCounter", new Vector3(-1.405f, 0, 0));
            Solid(salesCounter, new Vector3(0, .50f, 0), new Vector3(4.09f, 1f, .60f));
            var leaf = new GameObject("RaisedServiceLeaf").transform;
            leaf.SetParent(salesCounter, false);
            Solid(leaf, new Vector3(1.9285f, 1.4105f, 0), new Vector3(.271f, .855f, .59f));
            var display = Model(root, shelf, "MerchantShelf", new Vector3(0, 0, -1.665f));
            Solid(display, new Vector3(0, 1.03f, 0), new Vector3(1.78f, 2.06f, .39f));
            AddWing(root, "HallMerchantWingWest", 2.095f, false);
            AddWing(root, "HallMerchantWingEast", -2.095f, true);
            var merchant = Model(root, portrait, "Goldtooth", new Vector3(-.72f, 0, TavernMerchantMotion.LaneZ));
            Solid(merchant, new Vector3(0, .59f, .04f), new Vector3(.80f, 1.18f, .58f));
            var target = new GameObject("TalkToGoldtooth").transform;
            target.SetParent(merchant, false);
            // Hair/face/shoulders take the same direct PC ray and XRI trigger path as other interactions.
            Solid(target, new Vector3(0, 1.399f, .075f), new Vector3(.69f, .68f, .58f));
            var body = merchant.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var motion = merchant.gameObject.AddComponent<TavernMerchant>();
            motion._talk = target.gameObject.AddComponent<Pressable>();
            motion._talk.OnPress = motion.BeginGreeting;
            motion._shop = TavernMerchantShop.Build(root);

            foreach (var part in merchant.GetComponentsInChildren<Transform>())
            {
                if (part.name == "HeadEyesOpen") motion._eyesOpen = part;
                else if (part.name == "HeadEyesLaugh") motion._eyesLaugh = part;
            }
            motion.SetLaughFace(false);
            motion._motion = new TavernMerchantMotion(merchant);
            var audio = new GameObject("GoldtoothVoice").transform;
            audio.SetParent(merchant, false);
            audio.localPosition = new Vector3(0, 1.46f, .20f);
            motion._voice = audio.gameObject.AddComponent<AudioSource>();
            motion._voice.clip = Resources.Load<AudioClip>("PodzHallArt/GoldtoothGreeting");
            motion._voice.playOnAwake = false;
            motion._voice.spatialBlend = .72f;
            motion._voice.rolloffMode = AudioRolloffMode.Linear;
            motion._voice.minDistance = 1.1f;
            motion._voice.maxDistance = 6f;
            motion._voice.dopplerLevel = 0;
            motion._voice.volume = .86f;

            // Concealed warm fill on the merchandise; no torches behind the shelves.
            foreach (float x in new[] { -2.33f, -.64f, 2.23f })
                Prim.PointLight(root, new Vector3(x, 2.34f, -.28f),
                    new Color(1f, .82f, .61f), 3.28f, x == -.64f ? 1.78f : 1.36f);
        }

        static GameObject Asset(string name) => Resources.Load<GameObject>("PodzHallArt/" + name);

        static void AddWing(Transform root, string name, float x, bool block)
        {
            var pivot = new Vector3(x, 0, -1.665f);
            var art = Asset(name);
            if (!art) return;
            var wing = Model(root, art, name, pivot);
            // The other wing is behind the closed stair back, out of the walked volume.
            if (block) Solid(wing, new Vector3(0, 1.065f, 0), new Vector3(2.41f, 2.13f, .42f));
        }

        static Transform Model(Transform parent, GameObject asset, string name, Vector3 pos)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            KitchenArt.PrepareModel(Object.Instantiate(asset, holder, false));
            return holder;
        }

        static void Solid(Transform owner, Vector3 center, Vector3 size)
        {
            var collider = owner.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
        }

        bool CanTalk(PlayerRig rig)
        {
            return rig != null && rig.Cam != null && !rig.Health.IsDead && _shop != null && _shop.CanOpenMenu &&
                !_speaking && !HudPanel.ModalOpen && !DTime.Paused;
        }

        void BeginGreeting()
        {
            var rig = PlayerRig.I;
            if (!CanTalk(rig) || (rig.HeadPos - _voice.transform.position).sqrMagnitude > 3f * 3f) return;
            SetPrompt(false, rig);
            _speaking = true;
            _greetingStart = Time.unscaledTime;
            _opensAt = _greetingStart + Mathf.Max(LaughSeconds, _voice.clip ? _voice.clip.length : 0f);
            if (_voice.clip) _voice.Play();
            ShowCaption(rig, Greeting);
        }

        bool AimingAtMerchant(PlayerRig rig)
        {
            if (rig.IsXR)
                return VrRig.IsHovering(_talk);
            var cam = rig.Cam.transform;
            return rig.MouseCaptured && Rays.First(cam.position, cam.forward, TalkReach, rig.transform, out var hit) &&
                hit.collider.GetComponentInParent<Pressable>() == _talk;
        }

        void SetPrompt(bool show, PlayerRig rig)
        {
            if (show && !_prompt)
            {
                _prompt = new GameObject("GoldtoothTalkPrompt").transform;
                _prompt.SetParent(rig.Cam.transform, false);
                _prompt.localPosition = new Vector3(0, -.23f, HudPanel.Z);
                var black = new Color(.055f, .045f, .035f, .94f);
                var gold = new Color32(238, 200, 127, 255);
                Tile("PromptBack", 0, .010f, .38f, .092f, black, 20);
                Tile("KeyOutline", -.137f, .007f, .068f, .068f, gold, 21);
                Tile("KeyFace", -.137f, .004f, .059f, .059f, black, 22);
                _key = Prim.Text(_prompt, new Vector3(-.137f, 0, 0), "E", .051f, gold);
                _key.fontStyle = FontStyle.Bold;
                _key.GetComponent<MeshRenderer>().sortingOrder = 24;
                var label = Prim.Text(_prompt, new Vector3(-.081f, 0, 0), "Поговорить", .047f, gold, TextAnchor.MiddleLeft);
                label.GetComponent<MeshRenderer>().sortingOrder = 24;
                _prompt.gameObject.SetActive(false);

                void Tile(string name, float x, float z, float w, float h, Color color, int order)
                {
                    var r = Prim.Hud(Prim.Quad(name, _prompt, new Vector3(x, 0, z), new Vector2(w, h), color));
                    r.sortingOrder = order;
                    Prim.SetOverlayColor(r, color);
                }
            }
            if (!_prompt) return;
            if (_prompt.gameObject.activeSelf != show) _prompt.gameObject.SetActive(show);
            if (show && _promptXr != rig.IsXR)
            {
                _promptXr = rig.IsXR;
                _key.text = _promptXr ? "Курок" : "E";
                _key.characterSize = (_promptXr ? .019f : .051f) * 10f / 64f;
            }
        }

        void ShowCaption(PlayerRig rig, string text)
        {
            if (!_caption)
            {
                _caption = new GameObject("GoldtoothSubtitle").transform;
                _caption.SetParent(rig.Cam.transform, false);
                var shade = new Color(.04f, .033f, .026f, .94f);
                _captionBack = Prim.Hud(Prim.Quad("Back", _caption, Vector3.forward * .009f,
                    new Vector2(1f, .076f), shade));
                Prim.SetOverlayColor(_captionBack, shade);
                _captionBack.sortingOrder = 32;
                _captionLine = Prim.Text(_caption, Vector3.zero, "", .05f, new Color32(255, 244, 218, 255));
                _captionLine.name = "SubtitleText";
                _captionLine.GetComponent<MeshRenderer>().sortingOrder = 35;
            }
            float limit = Mathf.Max(.30f, Mathf.Min(rig.IsXR ? 1.00f : 1.45f, HudPanel.HalfW * 1.73f));
            _caption.localPosition = new Vector3(0, -HudPanel.HalfH * .81f, HudPanel.Z);
            _captionLine.text = text;
            _captionLine.characterSize = .05f * 10f / 64f;
            Prim.FitWidth(_captionLine, limit - .08f);
            _captionBack.transform.localScale = new Vector3(
                Mathf.Clamp(HudPanel.TextWidth(_captionLine) + .08f, .28f, limit), .076f, 1f);
            if (!_caption.gameObject.activeSelf) _caption.gameObject.SetActive(true);
        }

        void SetLaughFace(bool show)
        {
            if (!_eyesOpen || !_eyesLaugh) return;
            if (_eyesOpen.gameObject.activeSelf == show) _eyesOpen.gameObject.SetActive(!show);
            if (_eyesLaugh.gameObject.activeSelf != show) _eyesLaugh.gameObject.SetActive(show);
        }

        void EndGreeting()
        {
            _speaking = false;
            SetLaughFace(false);
            _voice.Stop();
            if (_caption) _caption.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var rig = PlayerRig.I;
            if (_speaking)
            {
                if (rig == null || rig.Health.IsDead || !_shop || !_shop.CanOpenMenu || HudPanel.ModalOpen ||
                    (rig.HeadPos - _voice.transform.position).sqrMagnitude > 3.3f * 3.3f)
                {
                    EndGreeting();
                }
                else if (Time.unscaledTime >= _opensAt)
                {
                    EndGreeting();
                    _shop.OpenMenu();
                }

            }
            float laughAge = Time.unscaledTime - _greetingStart;
            SetLaughFace(_speaking && laughAge >= .035f && laughAge <= LaughSeconds - .045f);
            if (!DTime.Paused)
            {
                float envelope = _speaking ? Mathf.SmoothStep(0, 1, laughAge / .08f) *
                    Mathf.SmoothStep(0, 1, (LaughSeconds - laughAge) / .19f) : 0;
                // Two short, damped nods blend with the ordinary glance and gait.
                float nod = envelope * (1.4f + 3.8f * Mathf.Sin(laughAge * Mathf.PI * 5.8f));
                if (_motion != null && _motion.Tick(DTime.Delta, rig, _shop.CanKeepMenu(rig), _speaking, nod, envelope))
                    Physics.SyncTransforms(); // Pressable follows the moving portrait before the aim check.
            }
            SetPrompt(CanTalk(rig) && AimingAtMerchant(rig), rig);
        }

        void OnDestroy()
        {
            if (_prompt) Destroy(_prompt.gameObject);
            if (_caption) Destroy(_caption.gameObject);
        }
    }
}
