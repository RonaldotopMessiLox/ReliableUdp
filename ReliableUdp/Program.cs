
using ReliableUdp;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

const int port = 5002;

// Проверка выбранного режима работы
if (args.Length == 0)
{
    Console.WriteLine("Укажите режим: server или client");
    return;
}

if (args[0].Equals("server", StringComparison.OrdinalIgnoreCase))
{
    await RunServerAsync();
}
else if (args[0].Equals("client", StringComparison.OrdinalIgnoreCase))
{
    await RunClientAsync();
}
else
{
    Console.WriteLine("Неизвестный режим.");
}

async Task RunServerAsync()
{
    // Создание юдп сервера
    using UdpClient server = new UdpClient(port);

    decimal balance = 0;

    // Хранение уже обработанных запросов
    Dictionary<Guid, Response> processedRequests = new();

    Console.WriteLine($"UDP-сервер запущен на порту {port}");
    Console.WriteLine("Ожидание запросов...");

    while (true)
    {
        // Получение запроса от клиента
        UdpReceiveResult received = await server.ReceiveAsync();

        try
        {
            string json = Encoding.UTF8.GetString(received.Buffer);

            // Преобразование полученных данных из JSON
            Request? request = JsonSerializer.Deserialize<Request>(json);

            if (request == null)
            {
                continue;
            }

            Console.WriteLine(
                $"Получен запрос {request.RequestId}");

            Response response;

            // Проверка на повторную отправку запроса
            if (processedRequests.TryGetValue(
                request.RequestId, out Response? previousResponse))
            {
                Console.WriteLine("Обнаружен повторный запрос.");

                response = previousResponse;
            }
            // Проверка корректности суммы
            else if (request.Amount <= 0)
            {
                response = new Response
                {
                    RequestId = request.RequestId,
                    Success = false,
                    Balance = balance,
                    Message = "Сумма должна быть больше нуля."
                };

                processedRequests.Add(request.RequestId, response);
            }
            else
            {
                // Пополнение баланса
                balance += request.Amount;

                response = new Response
                {
                    RequestId = request.RequestId,
                    Success = true,
                    Balance = balance,
                    Message = "Баланс успешно пополнен."
                };

                processedRequests.Add(request.RequestId, response);

                Console.WriteLine($"Новый баланс: {balance}");
            }

            // Отправка ответа клиенту
            byte[] responseBytes = Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(response));

            await server.SendAsync(responseBytes, received.RemoteEndPoint);
        }
        catch (JsonException)
        {
            Console.WriteLine("Получены некорректные данные.");
        }
    }
}

async Task RunClientAsync()
{
    // Создание юдп клиента
    using UdpClient client = new UdpClient();

    // Указание адреса и порта сервера
    IPEndPoint serverEndpoint = new IPEndPoint(
        IPAddress.Loopback,
        port);

    Console.WriteLine("UDP-клиент запущен.");
    Console.WriteLine("Введите сумму для пополнения или exit.");

    while (true)
    {
        Console.Write("> ");

        string? input = Console.ReadLine();

        if (string.Equals(input, "exit",
            StringComparison.OrdinalIgnoreCase))
        {
            break;
        }

        // Проверка введённой суммы
        if (!decimal.TryParse(input, out decimal amount))
        {
            Console.WriteLine("Введите корректное число.");
            continue;
        }

        // Создание запроса с уникальным идентификатором
        Request request = new Request
        {
            RequestId = Guid.NewGuid(),
            Amount = amount
        };

        // Отправка запроса с повторными попытками
        Response? response = await SendWithRetryAsync(
            client,
            serverEndpoint,
            request);

        if (response == null)
        {
            Console.WriteLine(
                "Сервер не ответил после всех попыток.");
            continue;
        }

        Console.WriteLine($"Результат: {response.Message}");
        Console.WriteLine($"Баланс: {response.Balance}");
    }
}

async Task<Response?> SendWithRetryAsync(
    UdpClient client,
    IPEndPoint serverEndpoint,
    Request request)
{
    // Настройка количества попыток и времени ожидания
    const int maxAttempts = 5;
    const int timeoutMilliseconds = 500;

    byte[] data = Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(request));

    for (int attempt = 1; attempt <= maxAttempts; attempt++)
    {
        Console.WriteLine(
            $"Отправка запроса. Попытка {attempt}/{maxAttempts}");

        // Отправка запроса серверу
        await client.SendAsync(data, serverEndpoint);

        // Создание тайм-аута ожидания ответа
        using CancellationTokenSource timeout =
            new CancellationTokenSource(
                TimeSpan.FromMilliseconds(timeoutMilliseconds));

        try
        {
            UdpReceiveResult received = await client.ReceiveAsync(
                timeout.Token);

            // Преобразование ответа из JSON
            Response? response = JsonSerializer.Deserialize<Response>(
                received.Buffer);

            // Проверка соответствия ответа отправленному запросу
            if (response == null ||
                response.RequestId != request.RequestId)
            {
                Console.WriteLine("Получен неподходящий ответ.");
                continue;
            }

            return response;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Тайм-аут ожидания ответа.");
        }
    }

    return null;
}
