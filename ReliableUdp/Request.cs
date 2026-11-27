using System;
using System.Collections.Generic;
using System.Text;

namespace ReliableUdp
{
    public class Request
    {
        public Guid RequestId { get; set; } // уникальный идентификатор запроса
        public decimal Amount { get; set; } // сумма, которую клиент хочет добавить к балансу
    }
}
