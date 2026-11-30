using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>One selectable block type and its placeholder look.</summary>
    [Serializable]
    public sealed class BlockDefinition
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private bool _isKeep;
        [SerializeField] private Material _material;

        /// <summary>Stable type identifier stored in castle state.</summary>
        public string Id => _id;
        /// <summary>Name shown in the build controls.</summary>
        public string DisplayName => _displayName;
        /// <summary>Whether this is the singular keep type.</summary>
        public bool IsKeep => _isKeep;
        /// <summary>Saved material included in the player build.</summary>
        public Material Material => _material;

        /// <summary>Define a block type for a palette asset.</summary>
        public BlockDefinition(string id, string displayName, bool isKeep, Material material)
        {
            _id = id;
            _displayName = displayName;
            _isKeep = isKeep;
            _material = material;
        }
    }

    /// <summary>Inspector-editable block type catalog. The palette must contain exactly one keep definition.</summary>
    [CreateAssetMenu(menuName = "Castle Architect/Block Palette")]
    public sealed class BlockPalette : ScriptableObject
    {
        [SerializeField] private List<BlockDefinition> _definitions = new List<BlockDefinition>();

        /// <summary>Ordered type list, selected with number keys from 1 (story 003c: one Building plus the Keep).</summary>
        public IReadOnlyList<BlockDefinition> Definitions => _definitions;

        /// <summary>The singular keep definition.</summary>
        public BlockDefinition Keep
        {
            get
            {
                BlockDefinition keep = null;
                foreach (BlockDefinition definition in _definitions)
                    if (definition.IsKeep)
                    {
                        if (keep != null) throw new InvalidOperationException("Palette has more than one keep type.");
                        keep = definition;
                    }
                return keep ?? throw new InvalidOperationException("Palette needs one keep type.");
            }
        }

        /// <summary>Look up a block type by its stable id.</summary>
        public BlockDefinition Find(string id)
        {
            foreach (BlockDefinition definition in _definitions)
                if (definition.Id == id) return definition;
            return null;
        }

        /// <summary>Set the catalog from authored definitions, as when creating a preview asset.</summary>
        public void SetDefinitions(IEnumerable<BlockDefinition> definitions)
        {
            _definitions = new List<BlockDefinition>(definitions);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (BlockDefinition definition in _definitions)
                if (definition == null || string.IsNullOrWhiteSpace(definition.Id) || !ids.Add(definition.Id))
                    throw new ArgumentException("Each block type needs a unique nonempty id.", nameof(definitions));
            _ = Keep;
        }
    }
}
