#include <iostream>
#include <string>
#include <sqlite3.h>
#include <chrono>
#include <thread>
#include <vector>
#include <mutex>
#include <random>

/* 
- A simple data collector that logs sensor data from multiple machines to a SQLite database.
- This implementation uses RAII (Resource Acquisition Is Initialization) for database management and ensures thread safety with a mutex.
- Real-world implementation would use thread-safe connection pooling and more robust error handling, 
  but this serves as a basic example for demonstration purposes.
*/

class DatabaseLogger {
private:
    sqlite3* db;
    std::mutex dbMutex;

public:
    DatabaseLogger(const std::string& dbPath) {
        if (sqlite3_open(dbPath.c_str(), &db) != SQLITE_OK) {
            throw std::runtime_error("Cannot open database");
        }
		std::cout << "Database opened successfully." << std::endl;
        createTable();
    }
    
    ~DatabaseLogger() {
        if (db) sqlite3_close(db);
		std::cout << "Database closed." << std::endl;
    }
    
    // Delete copy constructor and assignment (prevent copying)
    DatabaseLogger(const DatabaseLogger&) = delete;
    DatabaseLogger& operator=(const DatabaseLogger&) = delete;
    
    void createTable() {
        const char* sql = 
            "CREATE TABLE IF NOT EXISTS sensor_log ("
            "  logID INTEGER PRIMARY KEY AUTOINCREMENT,"
            "  machineID TEXT NOT NULL,"
            "  timestamp DATETIME DEFAULT CURRENT_TIMESTAMP,"
            "  sensor_type TEXT NOT NULL,"
            "  value REAL,"
            "  status TEXT"
            ");";
        
        char* errMsg = nullptr;
        if (sqlite3_exec(db, sql, nullptr, nullptr, &errMsg) != SQLITE_OK) {
            std::string error = errMsg;
            sqlite3_free(errMsg);
            throw std::runtime_error("SQL error: " + error);
        }
        else {
			std::cout << "Table created or already exists." << std::endl;
        }
    }
    
    bool logSensorData(const std::string& machineID, const std::string& sensorType, 
                       double value, const std::string& status) {
        std::lock_guard<std::mutex> lock(dbMutex);
        
        const char* sql = "INSERT INTO sensor_log (machineID, sensor_type, value, status) VALUES (?, ?, ?, ?);";
        sqlite3_stmt* stmt;
        
        if (sqlite3_prepare_v2(db, sql, -1, &stmt, nullptr) != SQLITE_OK) {
            std::cerr << "Prepare failed: " << sqlite3_errmsg(db) << std::endl;
            return false;
        }
        
        sqlite3_bind_text(stmt, 1, machineID.c_str(), -1, SQLITE_TRANSIENT);
        sqlite3_bind_text(stmt, 2, sensorType.c_str(), -1, SQLITE_TRANSIENT);
        sqlite3_bind_double(stmt, 3, value);
        sqlite3_bind_text(stmt, 4, status.c_str(), -1, SQLITE_TRANSIENT);
        
        int rc = sqlite3_step(stmt);
        sqlite3_finalize(stmt);
        
        if (rc != SQLITE_DONE) {
            std::cerr << "SQL error: " << sqlite3_errmsg(db) << std::endl;
            return false;
        }
        
        std::cout << "Data logged successfully for " << machineID << std::endl;
        return true;
    }
};

void runMachine(int machineID, DatabaseLogger& logger) {
    std::cout << "Running machine " << machineID << std::endl;
    using namespace std::chrono_literals;
    
    // Create thread-local random engine with unique seed
    std::random_device rd;
    std::mt19937 gen(rd() + machineID);  // Seed with random_device + machineID
    std::uniform_real_distribution<> dist(0.0, 10.0);  // Range: 0-10
    
    for (int i = 0; i < 100; ++i) {
        std::this_thread::sleep_for(100ms);
        double sensorValue = 100.0 + dist(gen);  // 100.0 to 110.0
        std::string status = (sensorValue > 109.0) ? "ALERT" : "OK";
        logger.logSensorData("Machine-" + std::to_string(machineID), "Temperature", sensorValue, status);
    }
}

int main() {
    try {
        DatabaseLogger logger("../telecom_data.db");
        
        std::cout << "Enter number of machines to simulate: ";
        int numMachines;
        std::cin >> numMachines;
        
        std::vector<std::thread> threads;
        for (int i = 0; i < numMachines; ++i) {
            threads.emplace_back(runMachine, i + 1, std::ref(logger));
        }
        
        for (auto& t : threads) {
            t.join();
        }
        
    } catch (const std::exception& e) {
        std::cerr << "Error: " << e.what() << std::endl;
        return -1;
    }
    
    return 0;
}