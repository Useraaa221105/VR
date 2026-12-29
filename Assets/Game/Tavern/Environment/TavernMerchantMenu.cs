using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Podz
{
    // The overlay is drawn through world geometry. Aim against the same visible
    // button plane with the mouse or either controller, independently of the counter.
    [DefaultExecutionOrder(140)]
    internal sealed class TavernMerchantMenu : MonoBehaviour
    {
        const float Width = 1.88f, Height = 1.21f, Distance = 1.30f;
        const float ButtonZ = -.012f, CardWidth = .531f, CardHeight = .252f;
        const int PageSize = 6;
        const string IconPath = "PodzMerchantIcons/";
        static readonly Color Oak = new Color32(54, 35, 23, 255);
        static readonly Color Brass = new Color32(200, 151, 69, 255);
        static readonly Color Cream = new Color32(255, 239, 201, 255);
        static readonly Color Quiet = new Color32(182, 193, 172, 255);
        static readonly Color Pine = new Color32(21, 39, 33, 255);
        static readonly Color Moss = new Color32(32, 58, 47, 255);
        static readonly Color Mint = new Color32(112, 177, 132, 255);
        static readonly Color Green = new Color32(48, 96, 74, 255);
        static readonly Color Deep = new Color32(14, 27, 23, 255);
        static readonly Color Rust = new Color32(100, 51, 40, 255);
        static readonly int MainTexture = Shader.PropertyToID("_MainTex");

        sealed class Card
        {
            internal Transform Root;
            internal Renderer Border, Icon, CountBack;
            internal TextMesh Title, Price, Count;
            internal Pressable Target;
            internal string IconKey;
        }

        static TavernMerchantMenu _active;
        static int _closedFrame=-1;
        internal static bool ClosedThisFrame=>_closedFrame==Time.frameCount;
        internal static bool IsOpen => _active != null;
        internal static bool AllowsPress(Pressable p) => !ClosedThisFrame && (_active == null || ((!_active._xr || !XRIn.Primary(XRNode.LeftHand)) && p != null && p.isActiveAndEnabled && p.transform.IsChildOf(_active.transform)));
        internal static bool Owns(TavernMerchantShop shop) => _active != null && _active._shop == shop;

        readonly Card[] _cards = new Card[PageSize];
        readonly List<Pressable> _buttons = new List<Pressable>(16);
        readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();
        MaterialPropertyBlock _iconProperties;
        TavernMerchantShop _shop;
        PlayerRig _rig;
        TextMesh _wallet, _status, _pageText, _selection, _quantityText, _total;
        Renderer _selectionIcon, _tradeCoin, _buyRule, _sellRule;
        Transform _pager;
        Pressable _buyTab, _sellTab, _prev, _next, _minus, _plus, _confirm, _close, _hovered;
        Pressable _leftHover, _rightHover;
        Renderer _leftAim, _rightAim;
        bool _sell, _xr, _hadCapture;
        int _page, _selected, _quantity = 1, _openedFrame;
        float _refreshAt, _resultUntil;
        readonly MenuStickNavigation _navigation=new MenuStickNavigation();
        readonly bool[] _clickArmed=new bool[2];
        int _buttonPressFrame=-1;
        internal static string FocusedButton => _active==null||_active._navigation.Focus<0||_active._navigation.Focus>=_active._buttons.Count?"":_active._buttons[_active._navigation.Focus].name;
        Edge _vrClose;
        string _selectionIconKey, _result = "";
        Color _resultColor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _active=null;_closedFrame=-1; }

        internal static bool Show(TavernMerchantShop shop)
        {
            if (!shop.CanOpenMenu) return false;
            var rig = PlayerRig.I;
            var cam = rig.Cam.transform;
            var menu = new GameObject("TavernMerchantMenu").AddComponent<TavernMerchantMenu>();
            menu._shop = shop;
            menu._rig = rig;
            menu._xr = rig.IsXR;
            menu._hadCapture = !rig.IsXR && rig.MouseCaptured;
            menu._openedFrame = Time.frameCount;
            if (menu._xr)
            {
                var facing = Prim.PanelForward(cam, rig.transform, .35f);
                menu.transform.SetPositionAndRotation(cam.position + facing * Distance, Quaternion.LookRotation(facing, Vector3.up));
                menu._vrClose.Update(XRIn.Primary(XRNode.LeftHand));
            }
            else
            {
                menu.transform.SetParent(cam, false);
                menu.transform.localPosition = Vector3.forward * Distance;
                menu.ResizeDesktop();
            }
            menu.Build();
            menu._navigation.Reset(menu._buttons.IndexOf(menu._buyTab));
            Prim.OnTop(menu.transform);
            _active = menu;
            DTime.Paused = true;
            if (!menu._xr) rig.Capture(false);
            menu.Refresh();
            Sfx.Play(SfxId.Card, null, .55f);
            return true;
        }

        void ResizeDesktop()
        {
            var cam = _rig.Cam;
            float h = Distance * 2f * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
            float size = Mathf.Min(.89f * h / Height, .94f * h * cam.aspect / Width);
            transform.localScale = Vector3.one * Mathf.Clamp(size, .2f, 1.35f);
        }

        void Update()
        {
            if (_active != this) return;
            if (_rig != PlayerRig.I || !_shop || !_shop.CanKeepMenu(_rig) || _xr != _rig.IsXR)
            { Close(); return; }
            if (Time.frameCount == _openedFrame) return;

            if (_xr)
            {
                _vrClose.Update(XRIn.Primary(XRNode.LeftHand));
                if (_vrClose.Down) { Close(); return; }
                PollSticks();
                if(_active!=this)return;
                var left = Aim(_rig.Left, _leftAim);
                var right = Aim(_rig.Right, _rightAim);
                if (_leftHover != left || _rightHover != right)
                {
                    _leftHover = left;
                    _rightHover = right;
                    Refresh();
                }
            }
            else
            {
                if (DIn.Down(Key.Escape)) { Close(); return; }
                ResizeDesktop();
                var mouse = Mouse.current;
                var hovered = mouse == null ? null : HitPanel(_rig.Cam.ScreenPointToRay(mouse.position.ReadValue()), null);
                if (hovered != _hovered) { _hovered = hovered; Refresh(); }
                if (_hovered != null && DIn.LMB) _hovered.Press();
            }
            if (_active == this && Time.unscaledTime >= _refreshAt)
            {
                _refreshAt = Time.unscaledTime + .18f;
                Refresh();
            }
        }

        bool Eligible(int i)=>i>=0 && i<_buttons.Count && _buttons[i]!=null && _buttons[i].isActiveAndEnabled && _buttons[i].Interactable;
        Vector2 Center(int i)
        {
            var v=transform.InverseTransformPoint(_buttons[i].transform.position);
            return new Vector2(v.x,v.y);
        }
        void PollSticks()
        {
            var l=_rig.Left;var r=_rig.Right;
            Vector2 a=l.CurrentTrackingAvailable?XRIn.Stick(XRNode.LeftHand):Vector2.zero;
            Vector2 b=r.CurrentTrackingAvailable?XRIn.Stick(XRNode.RightHand):Vector2.zero;
            if(_navigation.TickPair(a,l.CurrentTrackingAvailable,b,r.CurrentTrackingAvailable,_buttons.Count,Eligible,Center))Refresh();
            ClickStick(l,0);if(_active==this)ClickStick(r,1);
        }
        void ClickStick(HandController hand,int side)
        {
            if(!hand.CurrentTrackingAvailable){_clickArmed[side]=false;return;}
            if(!XRIn.StickClick(hand.Node)){_clickArmed[side]=true;return;}
            if(!_clickArmed[side])return;
            _clickArmed[side]=false;
            _navigation.Use();PressFocused();
        }
        void PressFocused()
        {
            _navigation.Ensure(_buttons.Count,Eligible);
            int i=_navigation.Focus;
            if(Eligible(i)&&VrRig.AllowsTriggerPress(_buttons[i]))VrRig.DispatchTriggerPress(_buttons[i]);
        }
        internal static bool HandleStickTrigger(HandController hand)=>HandleRay(hand);
        internal static bool HandleRay(HandController hand)
        {
            if(ClosedThisFrame)return true;
            var menu=_active;
            if(menu==null||!menu._xr)return false;
            if(hand==null||!hand.CurrentTrackingAvailable||XRIn.Primary(XRNode.LeftHand))return true;
            var hit=menu.Aim(hand,null,true);
            if(hit!=null)
            {
                if(hit.Interactable&&VrRig.AllowsTriggerPress(hit))VrRig.DispatchTriggerPress(hit);
                return true;
            }
            if(menu._navigation.UsingStick)menu.PressFocused();
            return true; // No click-through to the tavern.
        }
        Pressable Aim(HandController hand, Renderer marker,bool includeDisabled=false)
        {
            if(marker!=null)marker.enabled=false;
            if(hand==null||!hand.CurrentTrackingAvailable)return null;
            var ray=new Ray(hand.transform.position,hand.transform.forward);
            if(Vector3.Dot(transform.forward,ray.direction)<=0)return null;
            return HitPanel(ray,marker,includeDisabled);
        }
        Pressable HitPanel(Ray ray, Renderer marker,bool includeDisabled=false)
        {
            var plane = new Plane(transform.forward, transform.TransformPoint(Vector3.forward * (ButtonZ - .007f)));
            if (!plane.Raycast(ray, out float distance)) return null;
            Vector3 at = ray.GetPoint(distance);
            var point = transform.InverseTransformPoint(at);
            if (Mathf.Abs(point.x) > Width * .5f || Mathf.Abs(point.y) > Height * .5f) return null;
            if (marker != null)
            {
                marker.transform.position = at;
                marker.enabled = true;
            }
            foreach (var button in _buttons)
            {
                if (!button.isActiveAndEnabled || (!includeDisabled&&!button.Interactable)) continue;
                var local = button.transform.InverseTransformPoint(at);
                if (Mathf.Abs(local.x) <= .5f && Mathf.Abs(local.y) <= .5f) return button;
            }
            return null;
        }

        void ReleaseModal()
        {
            if (_active != this) return;
            _active = null;
            _closedFrame=Time.frameCount;
            DTime.Paused = false;
            if (!_xr && _rig == PlayerRig.I && _rig != null && !_rig.IsXR)
                _rig.Capture(_hadCapture && (Application.isFocused || Application.isBatchMode));
        }

        void Close()
        {
            ReleaseModal();
            gameObject.SetActive(false);
            Destroy(gameObject);
            Sfx.Play(SfxId.Card, null, .4f);
        }

        void OnDisable() => ReleaseModal();

        void Build()
        {
            var t = transform;
            Tile("OuterOak", t, 0, 0, .040f, Width, Height, Oak);
            Tile("BrassInlay", t, 0, 0, .036f, Width - .013f, Height - .013f, Brass);
            Tile("InnerOak", t, 0, 0, .032f, Width - .035f, Height - .035f, Oak);
            Tile("LedgerFelt", t, 0, 0, .028f, Width - .054f, Height - .054f, Deep);
            Tile("Header", t, 0, .514f, .024f, 1.77f, .119f, Pine);
            Tile("HeaderRule", t, 0, .454f, .020f, 1.76f, .003f, Brass);
            Diamond("GuildMark", t, -.844f, .516f, .016f, .046f, Brass);
            Diamond("GuildInset", t, -.844f, .516f, .012f, .023f, Oak);
            Text(t, -.755f, .504f, "ЛАВКА ЗЛАТОЗУБА", .057f, Cream, .97f, TextAnchor.MiddleLeft);
            Tile("WalletWell", t, .552f, .514f, .020f, .365f, .073f, Deep);
            Coin(t, .422f, .514f, .046f);
            _wallet = Text(t, .686f, .504f, "", .055f, Cream, .235f, TextAnchor.MiddleRight);
            _wallet.name = "Balance";
            _close = Button(t, "Close", "×", .813f, .515f, .118f, .078f, .072f, Rust, Close);

            _buyTab = Button(t, "BuyTab", "Купить", -.435f, .394f, .844f, .086f, .055f, Green, () => ChangeTab(false));
            _sellTab = Button(t, "SellTab", "Продать", .435f, .394f, .844f, .086f, .055f, Moss, () => ChangeTab(true));
            _buyRule = Tile("ActiveBuy", t, -.435f, .353f, -.028f, .838f, .006f, Brass);
            _sellRule = Tile("ActiveSell", t, .435f, .353f, -.028f, .838f, .006f, Brass);

            for (int i = 0; i < _cards.Length; i++)
                BuildCard(t, i);

            _pager = Node("Pages", t, 0, -.276f);
            _prev = Button(_pager, "PagePrev", "‹  Назад", -.669f, 0, .345f, .082f, .045f, Moss, () => TurnPage(-1));
            _next = Button(_pager, "PageNext", "Далее  ›", .669f, 0, .345f, .082f, .045f, Moss, () => TurnPage(1));
            _pageText = Text(_pager, 0, 0, "", .042f, Cream, .906f, TextAnchor.MiddleCenter);

            Tile("CheckoutBorder", t, 0, -.430f, .018f, 1.76f, .167f, Brass);
            Tile("CheckoutPanel", t, 0, -.430f, .014f, 1.748f, .154f, Pine);
            Tile("SelectionWell", t, -.771f, -.432f, .003f, .115f, .115f, Deep);
            _selectionIcon = Tile("SelectedIcon", t, -.771f, -.432f, -.025f, .119f, .119f, Color.white);
            _selection = Text(t, -.697f, -.432f, "", .043f, Cream, .386f, TextAnchor.MiddleLeft);
            _selection.name = "SelectedName";

            Tile("Separator", t, -.278f, -.431f, .002f, .0025f, .115f, Brass);
            _minus = Button(t, "QuantityMinus", "−", -.183f, -.432f, .121f, .112f, .070f, Moss, () => ChangeQuantity(-1));
            Tile("QuantityWell", t, -.006f, -.432f, .002f, .204f, .107f, Deep);
            _quantityText = Text(t, -.006f, -.432f, "", .067f, Cream, .168f, TextAnchor.MiddleCenter);
            _quantityText.name = "Quantity";
            _plus = Button(t, "QuantityPlus", "+", .174f, -.432f, .121f, .112f, .070f, Moss, () => ChangeQuantity(1));

            _confirm = Button(t, "ConfirmTrade", "Купить", .558f, -.432f, .550f, .112f, .045f, Green, Trade);
            _confirm.Label.anchor = TextAnchor.MiddleLeft;
            _confirm.Label.alignment = TextAlignment.Left;
            _confirm.Label.transform.localPosition = new Vector3(.324f, -.432f, -.034f);
            _total = Text(t, .763f, -.431f, "", .050f, Cream, .240f, TextAnchor.MiddleRight);
            _total.name = "TradeTotal";
            _tradeCoin = Coin(t, .798f, -.432f, .041f);

            _status = Text(t, 0, -.521f, "", .040f, Quiet, 1.57f, TextAnchor.MiddleCenter);
            _status.name = "TradeStatus";
            Diamond("FooterLeft", t, -.846f, -.554f, .016f, .017f, Brass);
            Diamond("FooterRight", t, .846f, -.554f, .016f, .017f, Brass);
            if (_xr)
            {
                _leftAim = Pointer("LeftAim", Mint);
                _rightAim = Pointer("RightAim", new Color32(255, 208, 98, 255));
            }
        }

        Renderer Pointer(string key, Color color)
        {
            var marker = Prim.Hud(Tile(key, transform, 0, 0, 0, .016f, .016f, color));
            marker.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            marker.sortingOrder = Prim.OnTopOrder + 200;
            marker.enabled = false;
            return marker;
        }

        void BuildCard(Transform t, int i)
        {
            int col = i % 3, row = i / 3;
            var card = new Card { Root = Node("Card_" + i, t, .573f * (col - 1), .191f - .279f * row) };
            var root = card.Root;
            card.Border = Tile("CardFrame", root, 0, 0, -.009f, CardWidth + .017f, CardHeight + .014f, Moss);
            card.Target = Button(root, "Select_" + i, "", 0, 0, CardWidth, CardHeight, .03f, Pine, () => Choose(i));
            // Two concentric inlays make the illuminated icon well read separately from the price tag.
            Diamond("IconMount", root, 0, .024f, -.022f, .125f, Moss);
            Diamond("IconInset", root, 0, .024f, -.025f, .111f, Pine);
            card.Icon = Tile("ItemIcon", root, 0, .025f, -.030f, .184f, .184f, Color.white);

            Tile("UnitPriceChip", root, .178f, .088f, -.024f, .142f, .052f, Deep);
            Coin(root, .225f, .088f, .030f);
            card.Price = Text(root, .202f, .088f, "", .039f, Cream, .079f, TextAnchor.MiddleRight);
            card.Price.name = "UnitPrice";

            card.CountBack = Tile("StockChip", root, -.175f, .088f, -.024f, .143f, .052f, Deep);
            card.Count = Text(root, -.175f, .088f, "", .034f, Quiet, .126f, TextAnchor.MiddleCenter);
            card.Count.name = "AvailableStock";

            card.Title = Text(root, 0, -.083f, "", .046f, Cream, .488f, TextAnchor.MiddleCenter);
            card.Title.name = "ItemName";
            _cards[i] = card;
        }

        static Transform Node(string name, Transform parent, float x, float y)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, 0);
            return t;
        }

        static Renderer Tile(string name, Transform t, float x, float y, float z, float w, float h, Color c) =>
            Prim.Quad(name, t, new Vector3(x, y, z), new Vector2(w, h), c);

        static void Diamond(string name, Transform t, float x, float y, float z, float size, Color color) =>
            Tile(name, t, x, y, z, size, size, color).transform.localRotation = Quaternion.Euler(0, 0, 45f);

        Renderer Coin(Transform t, float x, float y, float size)
        {
            var tile = Tile("Coin", t, x, y, -.034f, size, size, Color.white);
            SetIcon(tile, "Coin");
            return tile;
        }

        void SetIcon(Renderer r, string key)
        {
            if (!_icons.TryGetValue(key, out var icon))
            {
                icon = Resources.Load<Texture2D>(IconPath + key);
                _icons.Add(key, icon);
            }
            r.enabled = icon != null;
            if (icon == null) return;
            _iconProperties ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_iconProperties);
            _iconProperties.SetTexture(MainTexture, icon);
            r.SetPropertyBlock(_iconProperties);
        }

        static TextMesh Text(Transform t, float x, float y, string value, float height, Color color, float maxWidth, TextAnchor anchor)
        {
            var tm = Prim.Text(t, new Vector3(x, y, -.045f), value, height, color, anchor);
            tm.fontStyle = FontStyle.Bold;
            Prim.FitWidth(tm, maxWidth);
            return tm;
        }

        Pressable Button(Transform t, string key, string label, float x, float y, float w, float h,
            float textSize, Color tone, System.Action press)
        {
            var b = Pressable.Create(label, t, new Vector3(x, y, ButtonZ), tone, () =>
            {
                if (_active == this && Time.frameCount != _openedFrame && _buttonPressFrame!=Time.frameCount)
                { _buttonPressFrame=Time.frameCount; press(); }
            }, new Vector3(w, h, .014f), textSize);
            b.name = key;
            b.Label.transform.localPosition = new Vector3(x, y, -.039f);
            b.Label.fontStyle = FontStyle.Bold;
            b.Label.color = Cream;
            Prim.FitWidth(b.Label, w - .020f);
            _buttons.Add(b);
            return b;
        }

        IReadOnlyList<TavernMerchantShop.Offer> Catalog => _sell ? _shop.Resales : _shop.Offers;
        int PageCount => Mathf.Max(1, (Catalog.Count + PageSize - 1) / PageSize);
        int SelectedIndex => _page * PageSize + _selected;
        bool SelectionValid=>SelectedIndex>=0 && SelectedIndex<Catalog.Count;
        int MaxQuantity => !SelectionValid ? 0 : _sell ? _shop.MaxSell(SelectedIndex) : _shop.MaxBuy(SelectedIndex);

        void ResetSelection()
        {
            _selected = 0;
            _quantity = 1;
            _result = "";
        }

        void ChangeTab(bool sell)
        {
            if (_sell == sell) return;
            _sell = sell;
            _page = 0;
            ResetSelection();
            Refresh();
        }

        void TurnPage(int by)
        {
            _page = Mathf.Clamp(_page + by, 0, PageCount - 1);
            ResetSelection();
            Refresh();
        }

        void Choose(int index)
        {
            if (index<0||index>=_cards.Length||!_cards[index].Root.gameObject.activeInHierarchy||
                _page*PageSize+index>=Catalog.Count||_selected==index) return;
            _selected = index;
            _quantity = 1;
            _result = "";
            Refresh();
        }

        void ChangeQuantity(int by)
        {
            if (by > 0 && _quantity < MaxQuantity) _quantity++;
            else if (by < 0 && _quantity > 1) _quantity--;
            _result = "";
            Refresh();
        }

        void Trade()
        {
            if(!SelectionValid)return;
            bool done;
            var message = _sell ? _shop.Sell(SelectedIndex, _quantity, out done) :
                _shop.Buy(SelectedIndex, _quantity, out done);
            _result = message;
            _resultUntil = Time.unscaledTime + 2.5f;
            _resultColor = done ? Mint : new Color(1f, .68f, .52f);
            Sfx.Play(done ? SfxId.Coin : SfxId.Warn, _shop.transform.position, .72f);
            Refresh();
        }

        void CardData(Card card, string title, string key, int price, string count, bool owned)
        {
            SetText(card.Title, title, .046f, .488f);
            SetText(card.Price, price.ToString(), .039f, .079f);
            SetText(card.Count, count, .034f, .126f);
            card.Count.color = owned ? Mint : Quiet;
            bool badge = count.Length > 0;
            card.CountBack.enabled = badge;
            if (card.IconKey != key)
            {
                card.IconKey = key;
                SetIcon(card.Icon, key);
            }
        }

        void Refresh()
        {
            SetText(_wallet, Wallet.Coins.ToString(), .055f, .235f);
            _buyRule.enabled = !_sell;
            _sellRule.enabled = _sell;
            _pager.gameObject.SetActive(PageCount > 1);
            _prev.SetInteractable(_page > 0);
            _next.SetInteractable(_page < PageCount - 1);
            string section = _sell ? "Мои запасы" : _page == 0 ? "Наборы и снаряжение" :
                _page == 1 ? "Зелья и ингредиенты" : "Ингредиенты";
            SetText(_pageText, $"{section}   ·   {_page + 1}/{PageCount}", .042f, .906f);

            string selectedName = "", selectedIcon = "";
            int selectedPrice = 0;
            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                int index = _page * PageSize + i;
                bool visible = index < Catalog.Count;
                card.Root.gameObject.SetActive(visible);
                if (!visible) continue;
                var offer = Catalog[index];
                bool owned = offer.Tool is ToolType type && _rig.Has(type);
                string badge = owned ? "Есть" : "";
                if (offer.Elixir || offer.Goods?.Length == 1)
                    badge = !offer.Elixir && Fridge.Infinite(offer.Goods[0]) ? "∞" : $"×{TavernMerchantShop.Stock(offer)}";
                card.Target.name = (_sell ? "Sell_" : "Buy_") + offer.Key;
                CardData(card, offer.Title, offer.Key, offer.Price, badge, owned);
                bool selected = _selected == i;
                Prim.SetOverlayColor(card.Border, selected ? Brass : Moss);
                Paint(card.Target, selected ? Green : Pine);
                if (selected) { selectedName = offer.Title; selectedIcon = offer.Key; selectedPrice = offer.Price; }
            }

            int max = MaxQuantity;
            _quantity = Mathf.Clamp(_quantity, 1, Mathf.Max(1, max));
            _minus.SetInteractable(_quantity > 1);
            _plus.SetInteractable(_quantity < max);
            _confirm.SetInteractable(max >= _quantity);
            _confirm.SetLabel(_sell ? "Продать" : "Купить");
            SetText(_quantityText, _quantity.ToString(), .067f, .168f);
            SetText(_selection, selectedName, .043f, .386f);
            if (_selectionIconKey != selectedIcon)
            {
                _selectionIconKey = selectedIcon;
                SetIcon(_selectionIcon, selectedIcon);
            }
            long total = (long)selectedPrice * _quantity;
            SetText(_total, (_sell ? "+" : "−") + total, .050f, .230f);
            _total.color = _confirm.Interactable ? Cream : Quiet;
            if (_tradeCoin.enabled) Prim.SetOverlayColor(_tradeCoin, _confirm.Interactable ? Color.white : Quiet);

            if (Time.unscaledTime >= _resultUntil) _result = "";
            var current = SelectionValid?Catalog[SelectedIndex]:null;
            string status = current?.Details??"Товар недоступен";
            if (current!=null&&max == 0)
                status = _sell ? _shop.SellBlocker(SelectedIndex, _quantity) : _shop.BuyBlocker(SelectedIndex, _quantity);
            else if (current!=null&&(current.Elixir || current.Goods?.Length == 1))
                status += $"   ·   В наличии {TavernMerchantShop.Stock(current)}   ·   Цена за штуку {selectedPrice} мон.";
            _status.color = _result.Length > 0 ? _resultColor : max == 0 ? new Color(1f, .68f, .52f) : Quiet;
            SetText(_status, _result.Length > 0 ? _result : status, .040f, 1.57f);
            Paint(_buyTab, _sell ? Moss : Green);
            Paint(_sellTab, _sell ? Green : Moss);
            Paint(_prev, Moss); Paint(_next, Moss);
            Paint(_minus, Moss); Paint(_plus, Moss);
            Paint(_confirm, Green);
            Paint(_close, Rust);
        }

        void Paint(Pressable button, Color color)
        {
            button.SetBaseColor(color);
            bool ray=_xr?button==_leftHover||button==_rightHover:button==_hovered;
            bool focus=_xr&&_navigation.UsingStick&&_navigation.Focus>=0&&_navigation.Focus<_buttons.Count&&_buttons[_navigation.Focus]==button;
            Prim.SetOverlayColor(button.GetComponent<Renderer>(), !button.Interactable ?
                Color.Lerp(Deep,color,.33f) : focus?Color.Lerp(color,Mint,.64f):ray?Color.Lerp(color,Brass,.53f):color);
            button.Label.color = button.Interactable ? Cream : Quiet;
        }

        static void SetText(TextMesh tm, string value, float height, float width)
        {
            if (tm.text == value) return;
            tm.text = value;
            tm.characterSize = height * 10f / tm.fontSize;
            Prim.FitWidth(tm, width);
        }
    }
}
