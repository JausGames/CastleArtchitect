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
            serialized.FindProperty("_window").objectReferenceValue=window;serialized.ApplyModifiedPropertiesWithoutUndo();set.InvalidateCache();
            var modules=new SerializedObject(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>("Assets/Data/DualModules/WallModules.asset"));
            modules.FindProperty("_houses").objectReferenceValue=set;modules.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log($"House pieces imported: {slots.Length+2} pieces; largest {largest} triangles; zero problems");
        }
    }
}
