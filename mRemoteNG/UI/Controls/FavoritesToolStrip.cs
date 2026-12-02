using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Config.Connections;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Resources.Language;
using mRemoteNG.Tree;

namespace mRemoteNG.UI.Controls
{
    /// <summary>
    /// One button per favorite connection (a connection whose Favorite property is set), which connects on a
    /// single click. Follows the connection tree: favorites added, removed, renamed or given a new icon show up
    /// straight away.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public class FavoritesToolStrip : ToolStrip
    {
        private static readonly HashSet<string> RelevantProperties =
        [
            nameof(ConnectionInfo.Favorite), nameof(ConnectionInfo.Name), nameof(ConnectionInfo.Icon),
            nameof(ConnectionInfo.Hostname)
        ];

        private readonly ToolStripLabel _label = new();
        private ConnectionTreeModel _treeModel;
        private bool _rebuildPending;
        private bool _initialized;

        public FavoritesToolStrip()
        {
            _label.Image = Properties.Resources.Favorite_16x;
            _label.DisplayStyle = ToolStripItemDisplayStyle.Image;
            Items.Add(_label);
            ApplyLanguage();
        }

        /// <summary>Starts following the connection tree. Call once the connections service exists.</summary>
        public void Initialize()
        {
            if (_initialized)
                return;

            _initialized = true;
            Runtime.ConnectionsService.ConnectionsLoaded += OnConnectionsLoaded;
            Track(Runtime.ConnectionsService.ConnectionTreeModel);
            Rebuild();
        }

        public void ApplyLanguage()
        {
            _label.ToolTipText = Language.Favorites;
            Rebuild();
        }

        private void OnConnectionsLoaded(object sender, ConnectionsLoadedEventArgs e)
        {
            Track(e.NewConnectionTreeModel);
            ScheduleRebuild();
        }

        private void Track(ConnectionTreeModel treeModel)
        {
            if (ReferenceEquals(_treeModel, treeModel))
                return;

            if (_treeModel != null)
            {
                _treeModel.CollectionChanged -= OnTreeCollectionChanged;
                _treeModel.PropertyChanged -= OnTreePropertyChanged;
            }

            _treeModel = treeModel;

            if (_treeModel != null)
            {
                _treeModel.CollectionChanged += OnTreeCollectionChanged;
                _treeModel.PropertyChanged += OnTreePropertyChanged;
            }
        }

        private void OnTreeCollectionChanged(object sender, NotifyCollectionChangedEventArgs e) => ScheduleRebuild();

        private void OnTreePropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == null || RelevantProperties.Contains(e.PropertyName))
                ScheduleRebuild();
        }

        /// <summary>Coalesces the burst of tree events from a load or a bulk edit into a single rebuild.</summary>
        private void ScheduleRebuild()
        {
            if (_rebuildPending || IsDisposed)
                return;

            if (!IsHandleCreated)
            {
                Rebuild();
                return;
            }

            _rebuildPending = true;
            BeginInvoke(new MethodInvoker(() =>
            {
                _rebuildPending = false;
                Rebuild();
            }));
        }

        private void Rebuild()
        {
            if (IsDisposed)
                return;

            SuspendLayout();
            try
            {
                for (int i = Items.Count - 1; i >= 0; i--)
                {
                    ToolStripItem item = Items[i];
                    if (ReferenceEquals(item, _label))
                        continue;

                    Items.RemoveAt(i);
                    item.Dispose();
                }

                List<ConnectionInfo> favorites = GetFavorites();
                foreach (ConnectionInfo favorite in favorites)
                    Items.Add(CreateButton(favorite));

                if (favorites.Count == 0)
                {
                    Items.Add(new ToolStripLabel(Language.NoFavorites)
                    {
                        Enabled = false,
                        ToolTipText = Language.NoFavoritesHint
                    });
                }
            }
            finally
            {
                ResumeLayout();
            }
        }

        private List<ConnectionInfo> GetFavorites()
        {
            if (_treeModel == null)
                return [];

            return _treeModel.RootNodes
                             .SelectMany(root => _treeModel.GetRecursiveFavoriteChildList(root))
                             .ToList();
        }

        private static ToolStripButton CreateButton(ConnectionInfo connectionInfo)
        {
            ToolStripButton button = new()
            {
                Text = connectionInfo.Name.Replace("&", "&&"),
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                Image = GetIcon(connectionInfo),
                ToolTipText = string.IsNullOrEmpty(connectionInfo.Hostname)
                    ? connectionInfo.Name
                    : $"{connectionInfo.Name} ({connectionInfo.Hostname})",
                Tag = connectionInfo
            };
            button.Click += (_, _) => Runtime.ConnectionInitiator.OpenConnection(connectionInfo);
            return button;
        }

        private static Image GetIcon(ConnectionInfo connectionInfo)
        {
            try
            {
                Icon icon = ConnectionIcon.FromString(connectionInfo.Icon);
                if (icon != null)
                    return icon.ToBitmap();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Favorites toolbar could not load a connection icon", ex, logOnly: true);
            }

            return Properties.Resources.Favorite_16x;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Track(null);
                if (_initialized)
                    Runtime.ConnectionsService.ConnectionsLoaded -= OnConnectionsLoaded;
            }

            base.Dispose(disposing);
        }
    }
}
