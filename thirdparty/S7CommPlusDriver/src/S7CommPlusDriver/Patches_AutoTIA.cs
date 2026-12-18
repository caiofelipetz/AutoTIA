#region License
/******************************************************************************
 * S7CommPlusDriver - AutoTIA extension (read-only Explore with AddressList)
 *
 * LGPL-3.0-or-later, (C) 2023 Thomas Wiens. Additions (C) 2026 AutoTIA.
 /****************************************************************************/
#endregion

using System;
using System.Collections.Generic;
using S7CommPlusDriver.Alarming;
using S7CommPlusDriver.ClientApi;

namespace S7CommPlusDriver
{
    public sealed class SubscriptionTagUpdate
    {
        public string Name { get; set; } = "";
        public object Value { get; set; }
        public short Quality { get; set; }
    }

    public partial class S7CommPlusConnection
    {
        public string TlsCaFile { get; set; }
        public string TlsCertFile { get; set; }
        public string TlsKeyFile { get; set; }
        public uint ActiveSubscriptionObjectId => m_SubscriptionObjectId;
        public uint ActiveAlarmSubscriptionObjectId => m_AlarmSubscriptionObjectId;

        /// <summary>
        /// Wait for one alarm subscription notification frame and decode AlarmsDai entries.
        /// </summary>
        public int AlarmSubscriptionPollOnce(int timeoutMs, int languageId, out List<AlarmsDai> alarms, out DateTime plcTimestamp)
        {
            alarms = new List<AlarmsDai>();
            plcTimestamp = DateTime.MinValue;
            try
            {
                m_LastError = 0;
                WaitForNewS7plusReceived(Math.Max(100, timeoutMs));
                if (m_LastError != 0) return m_LastError;

                var noti = Notification.DeserializeFromPdu(m_ReceivedPDU);
                if (noti == null) return S7Consts.errIsoInvalidPDU;

                plcTimestamp = noti.Add1Timestamp;
                if (noti.P2Objects != null)
                {
                    foreach (var p2 in noti.P2Objects)
                    {
                        var dai = AlarmsDai.FromNotificationObject(p2, languageId);
                        if (dai != null) alarms.Add(dai);
                    }
                }

                if (noti.NotificationCreditTick >= m_AlarmNextCreditLimit - 1)
                {
                    m_AlarmNextCreditLimit = (short)((m_AlarmNextCreditLimit + 5) % 255);
                    var setVarReq = new SetVariableRequest(ProtocolVersion.V2)
                    {
                        TransportFlags = 0x74,
                        InObjectId = m_AlarmSubscriptionObjectId,
                        Address = Ids.SubscriptionCreditLimit,
                        Value = new ValueInt(m_AlarmNextCreditLimit)
                    };
                    SendS7plusFunctionObject(setVarReq);
                }
                return 0;
            }
            catch (Exception)
            {
                return S7Consts.errIsoInvalidPDU;
            }
        }

        /// <summary>
        /// Wait for one subscription notification frame and decode updated tags.
        /// </summary>
        public int SubscriptionPollOnce(int timeoutMs, out List<SubscriptionTagUpdate> updates, out DateTime plcTimestamp)
        {
            updates = new List<SubscriptionTagUpdate>();
            plcTimestamp = DateTime.MinValue;
            try
            {
                m_LastError = 0;
                WaitForNewS7plusReceived(Math.Max(100, timeoutMs));
                if (m_LastError != 0) return m_LastError;

                var noti = Notification.DeserializeFromPdu(m_ReceivedPDU);
                if (noti == null) return S7Consts.errIsoInvalidPDU;

                plcTimestamp = noti.Add1Timestamp;
                if (noti.Values != null && m_SubscribedTags != null)
                {
                    foreach (var v in noti.Values)
                    {
                        if (m_SubscribedTags.TryGetValue(v.Key, out var tag))
                        {
                            tag.ProcessReadResult(v.Value, 0);
                            updates.Add(new SubscriptionTagUpdate
                            {
                                Name = tag.Name,
                                Value = tag.GetType().GetProperty("Value")?.GetValue(tag),
                                Quality = tag.Quality
                            });
                        }
                    }
                }

                if (noti.NotificationCreditTick >= m_NextCreditLimit - 1)
                {
                    m_NextCreditLimit = (short)((m_NextCreditLimit + 5) % 255);
                    SubscriptionSetCreditLimit(m_NextCreditLimit);
                }
                return 0;
            }
            catch (Exception)
            {
                return S7Consts.errIsoInvalidPDU;
            }
        }
        /// <summary>
        /// Execute a read-only Explore request with a custom AddressList of attribute IDs.
        /// </summary>
        public int ExploreWithAttributes(uint exploreId, List<uint> addressList, out List<PObject> objList, byte childsRecursive = 0)
        {
            objList = new List<PObject>();
            try
            {
                var exploreReq = new ExploreRequest(ProtocolVersion.V2)
                {
                    ExploreId = exploreId,
                    ExploreRequestId = Ids.None,
                    ExploreChildsRecursive = childsRecursive,
                    ExploreParents = 0,
                    WithIntegrityId = !PlaintextSessionActive
                };
                if (addressList != null)
                {
                    exploreReq.AddressList.AddRange(addressList);
                }

                int res = SendS7plusFunctionObject(exploreReq);
                if (res != 0) return res;

                m_LastError = 0;
                WaitForNewS7plusReceived(m_ReadTimeout);
                if (m_LastError != 0) return m_LastError;

                var exploreRes = ExploreResponse.DeserializeFromPdu(m_ReceivedPDU, !PlaintextSessionActive);
                if (exploreRes == null) return S7Consts.errIsoInvalidPDU;

                res = checkResponseWithIntegrity(exploreReq, exploreRes);
                if (res != 0) return res;

                if (exploreRes.Objects != null)
                    objList = exploreRes.Objects;

                return 0;
            }
            catch (Exception)
            {
                return S7Consts.errIsoInvalidPDU;
            }
        }
    }
}
