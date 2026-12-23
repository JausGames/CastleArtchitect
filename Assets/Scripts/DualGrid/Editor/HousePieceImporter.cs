using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>Imports story 047's single generated plaster and timber kit.</summary>
    public static class HousePieceImporter
    {
        /// <summary>Import, validate and link every house piece; throws on missing or broken pieces.</summary>
        [MenuItem("Castle Architect/Dual Grid/Import House Pieces")]
        public static void Import()
        {
            AssetDatabase.Refresh();
            const string path="Assets/Data/DualModules/HousePieces.asset";
            var set=AssetDatabase.LoadAssetAtPath<DualHousePieceSet>(path);
            if(set==null) { set=ScriptableObject.CreateInstance<DualHousePieceSet>(); AssetDatabase.CreateAsset(set,path); }
            var serialized=new SerializedObject(set);
            var slots=DualHousePieceSet.RequiredSlots().ToArray();
            var entries=serialized.FindProperty("_entries");entries.arraySize=slots.Length;
            int largest=0;
            Mesh Load(string name)
            {
                string source="Assets/Art/Buildings/House/"+name+".fbx";
                if(!(AssetImporter.GetAtPath(source) is ModelImporter importer)) throw new InvalidOperationException("Missing "+source);
                WallModuleImporter.Configure(importer);
                var mesh=AssetDatabase.LoadAllAssetsAtPath(source).OfType<Mesh>().First();
                largest=Math.Max(largest,mesh.triangles.Length/3);
                return mesh;
            }
            for(int i=0;i<slots.Length;i++)
            {
                int code=slots[i] & (DualWallModuleSet.CodeCount-1);bool top=slots[i]>=DualWallModuleSet.TopFlag;
                Mesh mesh=Load(DualHousePieceSet.PieceName(slots[i]));
                if(!DualWallModuleSet.CheckClosure(mesh.vertices,mesh.triangles,code,top,200,out string error)) throw new InvalidOperationException(error);
                var entry=entries.GetArrayElementAtIndex(i);entry.FindPropertyRelative("Slot").intValue=slots[i];entry.FindPropertyRelative("Mesh").objectReferenceValue=mesh;
            }
            serialized.FindProperty("_timber").objectReferenceValue=Load("HouseTimber");
            Mesh window=Load("HouseWindow");
            if(window.subMeshCount!=3 || window.triangles.Length/3>150)throw new InvalidOperationException("Window must be one mesh with frame/shutter/inset subsets and <=150 triangles");
            serialized.FindProperty("_window").objectReferenceValue=window;
            Mesh beam=Load("HouseBeam"),ledge=Load("HouseLedge"),quoin=Load("HouseQuoin"),stoneWindow=Load("HouseStoneWindow"),groove=Load("HouseGroove");
            if(beam.triangles.Length/3>60 || ledge.triangles.Length/3>60 || quoin.triangles.Length/3>60 || groove.triangles.Length/3>60)throw new InvalidOperationException("Beam, ledge and quoin must stay within 60 triangles");
            if(stoneWindow.subMeshCount!=2 || stoneWindow.triangles.Length/3>200)throw new InvalidOperationException("Stone window must be one mesh with surround/pane subsets and <=200 triangles");
            serialized.FindProperty("_beam").objectReferenceValue=beam;serialized.FindProperty("_ledge").objectReferenceValue=ledge;serialized.FindProperty("_quoin").objectReferenceValue=quoin;serialized.FindProperty("_stoneWindow").objectReferenceValue=stoneWindow;serialized.FindProperty("_groove").objectReferenceValue=groove;
            serialized.ApplyModifiedPropertiesWithoutUndo();set.InvalidateCache();
            Debug.Log($"House styles kit (story 048): beam width {set.BeamWidth:F4} stand-out {set.BeamStandout:F4} burial {set.BeamBurial:F4} end bevel {set.BeamEndBevel:F4}; ledge height {set.LedgeHeight:F4} stand-out {set.LedgeStandout:F4} end bevel {set.LedgeEndBevel:F4}; quoin height {set.QuoinHeight:F4} stand-out {set.QuoinStandout:F4} long {set.QuoinLong:F3} short {set.QuoinShort:F3}; stone window {stoneWindow.triangles.Length/3} triangles; course groove width {set.GrooveWidth:F4} depth {set.GrooveDepth:F4}");
            var modules=new SerializedObject(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>("Assets/Data/DualModules/WallModules.asset"));
            modules.FindProperty("_houses").objectReferenceValue=set;modules.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log($"House pieces imported: {slots.Length+7} pieces; largest {largest} triangles; zero problems");
        }
    }
}
