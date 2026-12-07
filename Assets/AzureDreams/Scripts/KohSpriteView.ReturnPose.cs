using UnityEngine;
namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        private Sprite[] _returnPoseFrames;
        private int _returnPoseTick = -1, _returnPoseOctant = 4;
        // DUNGEON.BIN return_magic_frames (0x800DD0F8): groups54..58,
        // update_return_magic_ascent selects the directional sequence as ascent begins.
        internal void PresentReturnPose(int tick)
        {
            _returnPoseTick = tick;
            if (tick >= 0 && _renderer)
            {
                PresentReturnPoseFrame(_returnPoseOctant);
                if(_rightWeapon)_rightWeapon.enabled=false;
                if(_leftShield)_leftShield.enabled=false;
            }
        }
        private bool PresentReturnPoseFrame(int octant)
        {
            if (_returnPoseTick < 0) return false;
            if (_returnPoseFrames == null)
            {
                var atlas = AssetMode.Load<Texture2D>("Tower/KohReturnPose");
                if (!atlas || atlas.width != 384 || atlas.height != 320) return false;
                _returnPoseFrames = new Sprite[30];
                for (int row=0;row<5;row++) for(int col=0;col<6;col++)
                    _returnPoseFrames[row*6+col]=Sprite.Create(atlas,new Rect(col*64,(4-row)*64,64,64),
                        new Vector2(.5f,11f/64f),48f,0,SpriteMeshType.FullRect);
            }
            // This extracted bank starts with prone/get-up cels, not a standing departure.
            // Keep its upright cel while ReturnMagicShow supplies the ascent and dissolve.
            const int colIndex = 5;
            int index=AtlasRowByOctant[octant]*6+colIndex;
            _renderer.sprite=HdPoseFrame("return",index,6,5,64,48f,new Vector2(32,11)) ?? _returnPoseFrames[index];
            _renderer.flipX=octant is >=1 and <=3;
            return true;
        }
        private void ReleaseReturnPoseFrames()
        {
            if(_returnPoseFrames==null)return;
            foreach(var frame in _returnPoseFrames)if(frame)Destroy(frame);
            _returnPoseFrames=null;
        }
    }
}
