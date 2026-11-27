using System;
using System.Collections.Generic;
using System.Text;

namespace ReliableUdp
{
    public class Response
    {
        public Guid RequestId { get; set; }                 // идентификатор запроса
        public bool Success { get; set; }                   // результат выполнения
        public decimal Balance { get; set; }                // текущий баланс
        public string Message { get; set; } = string.Empty; // текстовое сообщение
    }
}
