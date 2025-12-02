using Firebase;
using Firebase.Extensions;
using Firebase.Firestore;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

[Serializable]
public class Leaderboard : MonoBehaviour
{
    public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();

    public LeaderboardCell[] cells;

    public bool generateRanks = true;

    private void Start()
    {
        InitializeFirebase();
        //LoadFromFile();
        //SortLeaderboard();
        //PopulateCells();
        StartCoroutine(LoopRead());
    }


    IEnumerator LoopRead()
    {
        yield return new WaitForSeconds(4);

        ReadFirebaseLeaderboard();

        StartCoroutine(LoopRead());
    }

    void PopulateCells()
    {
        if (generateRanks)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (i < entries.Count)
                {
                    cells[i].PopulateCell(i + 1, entries[i].Name, entries[i].Score);
                    cells[i].gameObject.SetActive(true);
                }
                else
                {
                    cells[i].gameObject.SetActive(false);
                }
            }
        }
        else
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (i < entries.Count)
                {
                    cells[i].PopulateCell(entries[i].Name, entries[i].Score);
                    cells[i].gameObject.SetActive(true);
                }
                else
                {
                    cells[i].gameObject.SetActive(false);
                }
            }
        }
    }

    // Add a new score
    public void AddEntry(string name, int score)
    {
        entries.Add(new LeaderboardEntry(name, score));
        SortLeaderboard();
        PopulateCells();
    }



    // Sort entries from highest to lowest score
    private void SortLeaderboard()
    {
        entries = entries.OrderByDescending(e => e.Score).ToList();
    }



    //SAVING TO FIREBASE =================================================================================================



    private FirebaseFirestore db;
    private bool isFirebaseInitialized = false;


    private void InitializeFirebase()
    {
        // Check for Firebase dependencies and fix them if necessary
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            var dependencyStatus = task.Result;
            if (dependencyStatus == DependencyStatus.Available)
            {
                // Create and hold a reference to the FirebaseApp instance
                FirebaseApp app = FirebaseApp.DefaultInstance;

                // Get the Firestore instance
                db = FirebaseFirestore.DefaultInstance;
                Debug.Log("Firebase Firestore initialized successfully!");

                isFirebaseInitialized = true;

                // Example: Write an initial score once initialized
                //WritePlayerScore("PlayerOne", 100);


                ReadFirebaseLeaderboard();
            }
            else
            {
                Debug.LogError($"Could not resolve Firebase dependencies: {dependencyStatus}");
            }
        });
    }

    /// <summary>
    /// Writes a new document (LeaderboardEntryForFirestore object) to the 'leaderboard' collection.
    /// Firestore will automatically generate the document ID.
    /// </summary>
    public async void WritePlayerScore(string playerName, int newScore)
    {
        if (!isFirebaseInitialized)
        {
            Debug.LogError("Firebase is not initialized. Cannot write data.");
            return;
        }

        // 1. Create the data object using the new POCO class
        LeaderboardEntry dataToWrite = new LeaderboardEntry(playerName, newScore);

        // 2. Define the collection reference
        CollectionReference colRef = db.Collection("leaderboard");

        AddEntry(playerName, newScore);


        // 3. Add the document asynchronously, passing the C# object directly.
        // The Firestore SDK handles the serialization to the document format.
        await colRef.AddAsync(dataToWrite)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    Debug.LogError($"Failed to write document: {task.Exception}");
                    return;
                }

                if (task.IsCompleted)
                {
                    DocumentReference docRef = task.Result;
                    Debug.Log($"Document successfully written with ID: {docRef.Id}");

                }
            });
    }


    private const int LeaderboardLimit = 10;

    public async Task<List<LeaderboardEntry>> ReadFirebaseLeaderboard()
    {

        entries.Clear();

        if (!isFirebaseInitialized)
        {
            Debug.LogError("Firebase is not initialized. Cannot read data.");
            return entries;
        }

        try
        {
            // 1. Create a query: target the 'leaderboard' collection, order by 'score' descending, and limit the results.
            Query leaderboardQuery = db.Collection("leaderboard")
                .OrderByDescending("score");

            // 2. Execute the query asynchronously and get the snapshot.
            QuerySnapshot snapshot = await leaderboardQuery.GetSnapshotAsync();

            // 3. Iterate through the documents in the snapshot.
            foreach (DocumentSnapshot document in snapshot.Documents)
            {
                // 4. Deserialize the document into our C# class using ConvertTo<T>().
                // This requires the class to have [FirestoreData] and [FirestoreProperty] attributes.
                LeaderboardEntry entry = document.ConvertTo<LeaderboardEntry>();

                if (entry != null)
                {
                    entries.Add(entry);
                }
            }


            SortLeaderboard();
            PopulateCells();

            Debug.Log($"Successfully loaded {entries.Count} leaderboard entries.");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error reading leaderboard: {e.Message}");
        }

        return entries;
    }





    //SAVING TO LOCAL STORAGE=================================================================================================

    public static string FileName => Application.persistentDataPath + "/leaderboard.json";

    public void LoadFromFile()
    {
        if (File.Exists(FileName))
        {
            string json = File.ReadAllText(FileName);
            entries = JsonUtility.FromJson<LeaderboardListWrapper>(json)?.wrapperEntries ?? new List<LeaderboardEntry>();
        }
        else
        {
            entries = new List<LeaderboardEntry>();
        }
    }

    public void SaveToFile()
    {
        string json = JsonUtility.ToJson(new LeaderboardListWrapper { wrapperEntries = entries }, true);
        File.WriteAllText(FileName, json);
    }


    [ContextMenu("Clear Save")]
    public void ClearSaveFile()
    {
        if (File.Exists(FileName))
        {
            File.Delete(FileName);
            Debug.Log("Leaderboard save file deleted.");
        }
        else
        {
            Debug.Log("No leaderboard file to delete.");
        }

        entries.Clear(); // Clear in-memory list too
    }



    [System.Serializable]
    private class LeaderboardListWrapper
    {
        public List<LeaderboardEntry> wrapperEntries;
    }


}


[FirestoreData]
public class LeaderboardEntry
{
    // Use properties instead of fields for reliable serialization
    [FirestoreProperty("name")]
    public string Name { get; set; }

    [FirestoreProperty("score")]
    public int Score { get; set; }

    // Mandatory parameterless constructor for Firestore deserialization
    public LeaderboardEntry() { }

    // Constructor to easily create new entries
    public LeaderboardEntry(string name, int score)
    {
        Name = name;
        Score = score;
    }
}
