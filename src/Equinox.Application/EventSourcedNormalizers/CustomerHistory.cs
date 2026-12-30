using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Equinox.Domain.Core.Events;

namespace Equinox.Application.EventSourcedNormalizers
{
    public static class CustomerHistory
    {
        public static IList<CustomerHistoryData> ToJavaScriptCustomerHistory(IList<StoredEvent> storedEvents)
        {
            var sorted = CustomerHistoryDeserializer(storedEvents)
                .OrderBy(c => c.OccurredOn)
                .Select(c => c.Data);
            var list = new List<CustomerHistoryData>();
            var last = new CustomerHistoryData();

            foreach (var change in sorted)
            {
                var jsSlot = new CustomerHistoryData
                {
                    Id = change.Id == Guid.Empty.ToString() || change.Id == last.Id
                        ? ""
                        : change.Id,
                    Name = string.IsNullOrWhiteSpace(change.Name) || change.Name == last.Name
                        ? ""
                        : change.Name,
                    Email = string.IsNullOrWhiteSpace(change.Email) || change.Email == last.Email
                        ? ""
                        : change.Email,
                    BirthDate = string.IsNullOrWhiteSpace(change.BirthDate) || change.BirthDate == last.BirthDate
                        ? ""
                        : change.BirthDate.Substring(0,10),
                    Action = string.IsNullOrWhiteSpace(change.Action) ? "" : change.Action,
                    Timestamp = change.Timestamp,
                    Who = change.Who
                };

                list.Add(jsSlot);
                last = change;
            }
            return list;
        }

        private static List<(DateTime OccurredOn, CustomerHistoryData Data)> CustomerHistoryDeserializer(IEnumerable<StoredEvent> storedEvents)
        {
            var historyList = new List<(DateTime OccurredOn, CustomerHistoryData Data)>();

            foreach (var e in storedEvents)
            {
                var historyData = JsonSerializer.Deserialize<CustomerHistoryData>(e.Data);
                var occurredOn = DateTime.Parse(historyData.Timestamp);
                historyData.Timestamp = occurredOn.ToString("yyyy'-'MM'-'dd' - 'HH':'mm':'ss");

                switch (e.MessageType)
                {
                    case "CustomerRegisteredEvent":
                        historyData.Action = "Registered";
                        historyData.Who = e.User;
                        break;
                    case "CustomerUpdatedEvent":
                        historyData.Action = "Updated";
                        historyData.Who = e.User;
                        break;
                    case "CustomerRemovedEvent":
                        historyData.Action = "Removed";
                        historyData.Who = e.User;
                        break;
                    default:
                        historyData.Action = "Unrecognized";
                        historyData.Who = e.User ?? "Anonymous";
                        break;

                }
                historyList.Add((occurredOn, historyData));
            }

            return historyList;
        }
    }
}