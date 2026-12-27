using System;
using Chasm;
using Chasm.Gameplay;
using bitkid.common.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChasmAP
{
    // The Archipelago logo, scaled down to the size of the game's item pictures. It is only added in memory.
    // Archipelago logo (c) 2022 by Krista Corkos and Christopher Wilson, CC BY-NC 4.0, http://creativecommons.org/licenses/by-nc/4.0/
    static class ApIcon
    {
        const int Size = 18;
        static readonly string Pixels = // RRGGBB, dots are see-through
            "............................................................................................................" +
            "..........................................CC7883CD7885CD7885CB7883.........................................." +
            "....................................C97682E08491C77581C87581E08491C87781...................................." +
            "..........................................CD7884CD7885CC7884CE7885.........................................." +
            "............EDE390FFF49CFCF19AFEF29BF4F893......D07A87CF7986......63CF717ECF7D7CCE7C7ED07E74C174............" +
            "......EEE190FFF39CECE290EDE291EEE391FFF69E......C26E80CF7082......82D38174C17474C27474C1747DD07D............" +
            "......EEE391FFF9A1F7EB97F0E591F6EB97FFFFA6F4F692C26A7FD56F8365CF7189DD877AC97A74C3747AC97A82D68274C174......" +
            "......ECE191FFF294..................FFF697..................70C57478D178..................73CC7476C076......" +
            "..................727CC9737DC47179C9....................................D995D0D396CBD996D1.................." +
            "............7A82C28088C97A82C18088C97B83C3........................D29AC9D69FCECD97C5D79FCECE98C6............" +
            "......767EBC7C85C7767DBC757DBC7C84C57480C5........................CF97CBD39BCAC993C1C892C1D49CCCC894C1......" +
            "......757DBC7B83C5757DBD7E85C7727EC2......E5A880E3A883E4A883E3A67F......CD95C8D59CCCC994C1D39ACBCA93C1......" +
            "............8088CC767EBD7A83C5......DFA278EDAF8BD8A07CD8A07CEFB08BD9A177......D39ACACB95C3DAA0D2............" +
            "............757CBD7E86C8717CBE......DAA07CD9A07DD9A07DD9A07DD9A07DD9A07C......C791C2D69DCDCA93C1............" +
            "....................................D99F7CDAA17DD89F7DD89F7DDBA17DD89F7C...................................." +
            "....................................D89F7DEDAF89D89F7CD89F7CEEAF89D8A07D...................................." +
            "..........................................DBA27FDDA47FDDA37FDDA37F.........................................." +
            "............................................................................................................";
        static TextureWrap wrap;
        static bool failed;

        public static Color[] Colors()
        {
            var c = new Color[Size * Size];
            for (int i = 0; i < c.Length; i++)
                if (Pixels[i * 6] != '.') { int v = Convert.ToInt32(Pixels.Substring(i * 6, 6), 16); c[i] = new Color(v >> 16, v >> 8 & 255, v & 255); }
            return c;
        }

        // Only on the game's own thread. False = keep the picture it has.
        public static bool PutOn(Item item)
        {
            if (wrap == null && !failed)
            {
                try
                {
                    var t = new Texture2D(GlobalShare.GraphicsDevice, Size, Size);
                    t.SetData(Colors());
                    wrap = new TextureWrap { Texture = t, TexturePath = "ap" };
                }
                catch (Exception e) { failed = true; Log.Write("ERROR making the AP icon: " + e); }
            }
            if (wrap == null) return false;
            item.Texture = new AtlasTexture(wrap, new Rectangle(0, 0, Size, Size));
            item.IconOffset = Point.Zero;
            return true;
        }
    }
}
