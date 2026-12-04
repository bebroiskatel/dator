using System;
using System.Collections.Generic;
using Data;
using UnityEngine;

namespace Logic.Managers
{
    public class DeckManager : MonoBehaviour
    {
        private List<CardData> playerDraftCards = new List<CardData>();
        private List<CardData> mainDeck = new List<CardData>();
    }
}