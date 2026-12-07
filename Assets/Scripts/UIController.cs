using System.Collections.Generic;
using UnityEngine;
using System.Linq;

/// <summary>
/// Manages all UI views in the game. On init it instantiates every view
/// listed in the UI prefab's UiViewsList, parents each under its assigned
/// canvas layer, and provides the show/hide/query API used by the rest of
/// the game code.
///
/// Key behaviors:
///   - ShowUiView(view) hides all OTHER views (or just the ones that
///     self-hide), then shows the requested view.
///   - GetUiView&lt;T&gt;() finds a view by its concrete type.
///   - HideAllUiViews() hides everything (e.g. on scene teardown).
/// </summary>
public class UIController : MonoBehaviour
{
    [SerializeField]
    private List<UiLayerRoot> GuiLayerRoots = new List<UiLayerRoot>();
    
    private UiViewsList UiViews;
    private List<UiView> UiViewInstances = new List<UiView>();

    /// <summary>
    /// Instantiates all UI views from the UiViewsList, parents them under
    /// their assigned canvas layers, and returns this controller for
    /// chaining (e.g. Instantiate(...).GetComponent<UIController>().Init()).
    /// </summary>
    public UIController Init()
    {
        UiViews = GetComponent<UiViewsList>();
        if (UiViews == null)
        {
            // Defensive (§2.5): a UI prefab without UiViewsList would NRE here and
            // take the whole boot down; log once and leave the (empty) view list.
            Debug.LogError("[UIController] This UI prefab has no UiViewsList component — no views will be instantiated.");
            return this;
        }

        UiViewInstances = InstantiateViews(UiViews);

        return this;
    }

    /// <summary>
    /// Instantiates each view in the list and parents it under the correct
    /// canvas layer root.
    /// </summary>
    private List<UiView> InstantiateViews(UiViewsList uiViews)
    {
        List<UiView> viewInstances = new List<UiView>();

        uiViews.Views.ForEach(x =>
        {
            if (x.View == null)
            {
                // A list row with no prefab would instantiate a blank GameObject;
                // skip it so the remaining views still boot (§2.5 robustness).
                Debug.LogError("[UIController] UiViewsList row has no view prefab — skipped.");
                return;
            }

            UiView view = Instantiate<UiView>(x.View);
            viewInstances.Add(view);
            ParentUiObjectToLayerRoot(x.UiLayer, view.gameObject);
        });

        return viewInstances;
    }

    /// <summary>
    /// Shows the given view and hides the others.
    ///   - If _hideOtherViews is true: ALL other views are hidden.
    ///   - If false: only views flagged CloseWhenAnotherViewOpens are hidden.
    /// Returns the shown view for chaining.
    ///
    /// FIXED 2026-12-01 ("UI still does not show up"): the method's NAME promises
    /// "show", but it only ever HID the other views and returned the target without
    /// activating it — visibility depended on each caller remembering to append
    /// `.Show()`. One forgotten call = an invisible screen with zero errors, exactly
    /// the class of bug that eats hours. Now activation lives HERE (single
    /// responsibility §2.7: UIController owns view visibility), and callers may keep
    /// their `.Show()` chains — Show() is idempotent (SetActive(true) twice = no-op).
    /// </summary>
    public UiView ShowUiView(UiView view, bool _hideOtherViews = true, UiView _showViewWhenThisHides = null)
    {
        if (view != null)
        {
            if (_hideOtherViews)
                UiViewInstances.Where(viewInstance => viewInstance != view).ToList().ForEach(itemToClose => itemToClose.Hide());
            else
                UiViewInstances.Where(viewInstance => viewInstance != view && viewInstance.CloseWhenAnotherViewOpens).ToList().ForEach(itemToClose => itemToClose.Hide());

            view.Show();
        }

        return view;
    }

    /// <summary>
    /// Shows a view by its concrete type. Searches the instantiated views
    /// for the first one whose type matches T, then delegates to ShowUiView.
    /// </summary>
    public T ShowUiView<T>(UiView _showViewWhenThisHides = null, bool _hideOtherViews = true) where T : UiView
    {
        // FirstOrDefault, NOT First: a missing view must not throw — the LogError
        // below is the intended report and callers null-check the result (§2.5).
        T view = UiViewInstances.OfType<T>().FirstOrDefault();
        if (view == null)
            Debug.LogError("UiView with \"" + typeof(T) + "\" not found.");

        ShowUiView(view, _hideOtherViews, _showViewWhenThisHides);
        return view;
    }

    /// <summary>Finds and returns the first instantiated view of type T, or null.</summary>
    public T GetUiView<T>()
    {
        return UiViewInstances.Select(v => v).OfType<T>().FirstOrDefault();
    }

    /// <summary>Returns the canvas layer root GameObject for the given layer.</summary>
    private GameObject GetUiLayerRootObject(UiElement.ElementLayers layer)
    {
        // FirstOrDefault instead of Single: a missing layer root must not throw out of
        // Init and take the whole boot down; the LogError below is the report (§2.5).
        UiLayerRoot entry = GuiLayerRoots.FirstOrDefault(x => x.UiLayer == layer);
        if (entry == null || entry.LayerRoot == null)
        {
            Debug.LogError("[UIController] No canvas layer root configured for layer \"" + layer + "\" in this UI prefab.");
        }

        return entry?.LayerRoot;
    }

    /// <summary>
    /// Parents a UI view under its assigned canvas layer root, resets its
    /// local transform to identity, and stretches it to fill the canvas.
    ///
    /// FIXED 2026-12-07 round 7 ("the HUD prefab looks right in the editor but the game
    /// shows everything in one blob at the bottom-left corner"): offsetMin/offsetMax only
    /// stretch a rect whose ANCHORS already span the parent (0,0)-(1,1). A view authored
    /// with anchors (0,0)-(0,0) collapses to a zero-size rect sitting in the parent's
    /// corner, and every child anchored to its own top edge then lands at the bottom-left
    /// of the screen. Anchors are set HERE so correctness does not depend on how each view
    /// prefab was authored (§2.7: UIController owns view placement).
    /// </summary>
    private void ParentUiObjectToLayerRoot(UiElement.ElementLayers uiLayer, GameObject guiObject)
    {
        GameObject layerRoot = GetUiLayerRootObject(uiLayer);
        if (layerRoot == null) return; // logged above; leave the view where Instantiate put it

        guiObject.transform.SetParent(layerRoot.transform);
        guiObject.transform.localScale = Vector3.one;
        guiObject.transform.localPosition = Vector3.zero;

        RectTransform rect = guiObject.GetComponent<RectTransform>();
        if (rect == null) return; // a view without a RectTransform cannot be stretched
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>Hides ALL instantiated views (stops their coroutines).</summary>
    public void HideAllUiViews()
    {
        UiViewInstances.ForEach(itemToClose => itemToClose.Hide(true));
    }   
}
