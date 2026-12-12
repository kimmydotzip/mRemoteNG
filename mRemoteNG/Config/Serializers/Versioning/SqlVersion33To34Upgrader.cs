using System;
using System.Runtime.Versioning;
using mRemoteNG.Config.DatabaseConnectors;

namespace mRemoteNG.Config.Serializers.Versioning
{
    /// <summary>Adds the camera and plug and play device redirection columns.</summary>
    [SupportedOSPlatform("windows")]
    public class SqlVersion33To34Upgrader(IDatabaseConnector databaseConnector) : IVersionUpgrader
    {
        private readonly Version _version = new(3, 4);
        private readonly IDatabaseConnector _databaseConnector = databaseConnector ?? throw new ArgumentNullException(nameof(databaseConnector));

        public bool CanUpgrade(Version currentVersion)
        {
            return currentVersion <= _version && currentVersion < _version;
        }

        public Version Upgrade()
        {
            const string mySqlAlter = @"
ALTER TABLE tblCons ADD COLUMN `RedirectCameras` tinyint NOT NULL DEFAULT 0;
ALTER TABLE tblCons ADD COLUMN `InheritRedirectCameras` tinyint NOT NULL DEFAULT 0;
ALTER TABLE tblCons ADD COLUMN `RedirectPnpDevices` tinyint NOT NULL DEFAULT 0;
ALTER TABLE tblCons ADD COLUMN `InheritRedirectPnpDevices` tinyint NOT NULL DEFAULT 0;";
            const string msSqlAlter = @"
ALTER TABLE tblCons ADD RedirectCameras bit NOT NULL DEFAULT 0;
ALTER TABLE tblCons ADD InheritRedirectCameras bit NOT NULL DEFAULT 0;
ALTER TABLE tblCons ADD RedirectPnpDevices bit NOT NULL DEFAULT 0;
ALTER TABLE tblCons ADD InheritRedirectPnpDevices bit NOT NULL DEFAULT 0;";
            return SqlVersionUpgradeExecutor.Upgrade(_databaseConnector, _version, msSqlAlter, mySqlAlter);
        }
    }
}
