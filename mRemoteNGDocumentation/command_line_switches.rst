*********************
Command-Line Switches
*********************

The following commandlline switches are supported by mRemoteNG:

``/cons: PathToConnectionsFile``
``/c: PathToConnectionsFile``

 Loads the connections file from the given path. This path can be a:
 - full file path
 - path relative to the current directory
 - path relative to the mRemoteNG application directory
 - path relative to the mRemoteNG default connection file directory

``/connect Name``
``/connect Folder/Subfolder/Name``
``/x Name``

 Opens one connection from the connections file once it has loaded. Give the
 connection's name, or its folder path in the connection tree when the name is
 used more than once, for example ``/connect "Work/Servers/DC01"``. Names are not
 case sensitive. Folders are never opened. If no connection matches, or more than
 one does, nothing is opened and a warning is shown in the Notifications panel.

 When "Allow only a single instance of the application" is turned on and
 mRemoteNG is already running, the connection opens in the running window.

 Can be combined with ``/c`` to pick a connection from another connections file.

``/reset``

 Resets window position, panels and toolbars

``/resetpos``
``/rp``

 Reset the windows position

``/resetpanels``
``/rpnl``

 Resets all panel positions. Use this if you have troubles with panel layouts

``/resettoolbar``
``/rtbr``

 Resets the positions of all toolbars

``/noreconnect``
``/norc``

 Temporary disables reconnect to previously opened sessions.
 Use this if you have problems opening mRemoteNG after you
 enabled the setting and restarted mRemoteNG
