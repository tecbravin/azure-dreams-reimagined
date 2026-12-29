using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly Dictionary<(GUIStyle Source,int Size,bool Wrap),GUIStyle> _inventoryFitStyles = new();

        private static (Rect Items,Rect Stats,Rect Description) InventoryPanels(float width,float height,int familiarCount,bool familiarStatus)
        {
            const float gap=10f, descriptionHeight=112f;
            float totalWidth=Mathf.Min(900f,width-32f);
            float column=(totalWidth-gap)*.5f;
            float strip=56f;
            float mainHeight=Mathf.Max(120f,Mathf.Min(300f,height-32f-descriptionHeight-strip));
            float totalHeight=mainHeight+strip+descriptionHeight;
            float x=(width-totalWidth)*.5f,y=(height-totalHeight)*.5f;
            return (new Rect(x,y,column,mainHeight),new Rect(x+column+gap,y,column,mainHeight),
                new Rect(x,y+mainHeight+strip,totalWidth,descriptionHeight));
        }

        private readonly Dictionary<GUIStyle,GUIStyle> _inventoryNumberStyles=new();
        private GUIStyle InventoryNumberStyle(GUIStyle source)
        {
            if (!_inventoryNumberStyles.TryGetValue(source,out var result))
                _inventoryNumberStyles[source]=result=new GUIStyle(source){alignment=TextAnchor.MiddleRight};
            return result;
        }

        private GUIStyle InventoryEmphasisStyle(GUIStyle source) => InventoryFitStyle(source,Mathf.Max(MinTextSize,source.fontSize>0 ? source.fontSize : MinTextSize)+4,false);

        private GUIStyle InventoryFitStyle(GUIStyle source,int size,bool wrap)
        {
            size = Mathf.Max(LastResortTextSize, size);
            var key=(source,size,wrap);
            if(!_inventoryFitStyles.TryGetValue(key,out var result))
                _inventoryFitStyles[key]=result=new GUIStyle(source){fontSize=size,wordWrap=wrap,clipping=TextClipping.Clip,alignment=wrap ? TextAnchor.UpperLeft : source.alignment};
            return result;
        }

        // OnGUI runs at least twice per frame (Layout + Repaint) and every label used to
        // re-measure its text with CalcSize in a shrinking loop. The fitted style only depends
        // on (style, text, box size), so remember it. Bounded: evict a batch of old entries when full.
        private const int MaxFittedStyleCacheEntries=4096;
        private sealed class HudMeasurementCache<TKey, TValue>
        {
            private readonly Dictionary<TKey, TValue> _entries = new();
            private readonly Queue<TKey> _insertionOrder = new();

            internal bool TryGetValue(TKey key, out TValue value) => _entries.TryGetValue(key, out value);

            internal void Clear() { _entries.Clear(); _insertionOrder.Clear(); }

            internal void Add(TKey key, TValue value)
            {
                if (_entries.Count >= MaxFittedStyleCacheEntries)
                    for (int i = 0; i < 512; i++)
                        _entries.Remove(_insertionOrder.Dequeue());
                _entries.Add(key, value);
                _insertionOrder.Enqueue(key);
            }
        }

        private readonly HudMeasurementCache<(GUIStyle Source,string Value,int Width,int Height),GUIStyle> _inventoryFittedStyles=new();
        private readonly GUIContent _fitMeasureContent=new();

        // Cached text measurements for OnGUI code that measured the same string on every
        // event (Layout + Repaint + input, i.e. several times per frame): dialogue/log height,
        // speaker window, story choices... Keyed by style, text and quarter-pixel width.
        private readonly HudMeasurementCache<(GUIStyle Style,string Text,int Width),float> _textHeightCache=new();
        private readonly HudMeasurementCache<(GUIStyle Style,string Text),Vector2> _textSizeCache=new();

        private float CachedTextHeight(GUIStyle style,string text,float width)
        {
            text??=string.Empty;
            var key=(style,text,Mathf.RoundToInt(width*4f));
            if(_textHeightCache.TryGetValue(key,out float height)) return height;
            _fitMeasureContent.text=text;
            height=style.CalcHeight(_fitMeasureContent,width);
            _textHeightCache.Add(key, height);
            return height;
        }

        private Vector2 CachedTextSize(GUIStyle style,string text)
        {
            text??=string.Empty;
            var key=(style,text);
            if(_textSizeCache.TryGetValue(key,out var size)) return size;
            _fitMeasureContent.text=text;
            size=style.CalcSize(_fitMeasureContent);
            _textSizeCache.Add(key, size);
            return size;
        }

        /// <summary>Smallest HUD text size, in the virtual 640x480 layout: no style starts below it and
        /// the fit-to-box loops never shrink below it (they clip instead).</summary>
        internal const int MinTextSize=16;

        /// <summary>Only for text that would otherwise lose words: smaller than intended, but whole.</summary>
        internal const int LastResortTextSize=12;

        private GUIStyle InventoryFittedStyle(Rect rect,string value,GUIStyle source)
        {
            value ??= string.Empty;
            // Quarter-pixel keys: rect sizes come from float layout math.
            var key=(source,value,Mathf.RoundToInt(rect.width*4f),Mathf.RoundToInt(rect.height*4f));
            if(_inventoryFittedStyles.TryGetValue(key,out var cached)) return cached;
            int size=Mathf.Max(MinTextSize,source.fontSize>0 ? source.fontSize : MinTextSize);
            GUIStyle fitted;
            _fitMeasureContent.text=value;
            do
            {
                fitted=InventoryFitStyle(source,size,false);
                if(size<=LastResortTextSize)break;
                var measured=fitted.CalcSize(_fitMeasureContent);
                // Below the minimum only the width counts: a short row grows around its text (GrowToText).
                if(measured.x<=rect.width && (measured.y<=rect.height || size<=MinTextSize))break;
                size--;
            }while(true);
            _inventoryFittedStyles.Add(key, fitted);
            return fitted;
        }

        private void DrawInventoryFittedText(Rect rect,string value,GUIStyle source) =>
            DrawHudText(rect,value,InventoryFittedStyle(rect,value,source),dialogue:true);

        private bool DrawInventoryFittedButton(Rect rect,string value,bool selected=false)
        {
            var textRect=new Rect(rect.x+5f,rect.y,rect.width-10f,rect.height);
            return DrawInventoryButton(rect,value,selected,InventoryFittedStyle(textRect,value,_bodyStyle));
        }

        private void DrawInventoryParagraph(Rect rect,string value,int maxLines=4)
        {
            int size=Mathf.Max(MinTextSize,_messageStyle.fontSize>0 ? _messageStyle.fontSize : MinTextSize);
            GUIStyle fitted;
            do
            {
                fitted=InventoryFitStyle(_messageStyle,size,true);
                float limit=Mathf.Min(rect.height,Mathf.Max(1f,fitted.lineHeight)*maxLines+fitted.padding.vertical);
                // Cached: this shrink loop used to re-measure the description on every OnGUI event.
                if(size<=LastResortTextSize || CachedTextHeight(fitted,value,rect.width)<=limit+(size<=MinTextSize ? fitted.lineHeight*.5f : .1f))break;
                size--;
            }while(true);
            rect.height=Mathf.Min(rect.height,Mathf.Max(1f,fitted.lineHeight)*maxLines+fitted.padding.vertical);
            DrawHudText(rect,value,fitted,dialogue:true);
        }
    }
}
