using System;
using UnityEngine;

namespace DebtHunt.World
{
    // The plants of the ground cover that are painted on a sheet: wood fern, oak fern, cowberry. The list, its meshes and the sheet are written by
    // work/fern, nobody edits them by hand. WorldStreamingController draws them in place of what stands there in its own list.
    public sealed class Ferns : ScriptableObject
    {
        public Material material;
        public Mesh[] meshes;
        public int[] places;        // which entry of WorldStreamingController.cover each mesh replaces

        static Ferns active;
        internal static Ferns Active
        {
            get => active ? active : active=Resources.Load<Ferns>("Ferns");
            set => active=value;
        }

        internal Mesh At(int cover)
        {
            int i=Array.IndexOf(places,cover);
            return i<0 ? null : meshes[i];
        }
    }
}
