{
  "intervalMillis": 20,
  "size": 20,
  "durationMillis": 320,
  "project": {
    "name": "booster_thrust",
    "description": "Strong upward booster surge across VestBack and chest pressure on VestFront",
    "mediaFileDuration": 0,
    "layout": {
      "name": "Tactot",
      "type": "Tactot",
      "layouts": {
        "VestFront": [
          {
            "index": 0,
            "x": 0.22,
            "y": 0.16
          },
          {
            "index": 1,
            "x": 0.4,
            "y": 0.16
          },
          {
            "index": 2,
            "x": 0.6,
            "y": 0.16
          },
          {
            "index": 3,
            "x": 0.78,
            "y": 0.16
          },
          {
            "index": 4,
            "x": 0.22,
            "y": 0.33
          },
          {
            "index": 5,
            "x": 0.4,
            "y": 0.33
          },
          {
            "index": 6,
            "x": 0.6,
            "y": 0.33
          },
          {
            "index": 7,
            "x": 0.78,
            "y": 0.33
          },
          {
            "index": 8,
            "x": 0.22,
            "y": 0.5
          },
          {
            "index": 9,
            "x": 0.4,
            "y": 0.5
          },
          {
            "index": 10,
            "x": 0.6,
            "y": 0.5
          },
          {
            "index": 11,
            "x": 0.78,
            "y": 0.5
          },
          {
            "index": 12,
            "x": 0.22,
            "y": 0.67
          },
          {
            "index": 13,
            "x": 0.4,
            "y": 0.67
          },
          {
            "index": 14,
            "x": 0.6,
            "y": 0.67
          },
          {
            "index": 15,
            "x": 0.78,
            "y": 0.67
          },
          {
            "index": 16,
            "x": 0.22,
            "y": 0.84
          },
          {
            "index": 17,
            "x": 0.4,
            "y": 0.84
          },
          {
            "index": 18,
            "x": 0.6,
            "y": 0.84
          },
          {
            "index": 19,
            "x": 0.78,
            "y": 0.84
          }
        ],
        "VestBack": [
          {
            "index": 0,
            "x": 0.22,
            "y": 0.16
          },
          {
            "index": 1,
            "x": 0.4,
            "y": 0.16
          },
          {
            "index": 2,
            "x": 0.6,
            "y": 0.16
          },
          {
            "index": 3,
            "x": 0.78,
            "y": 0.16
          },
          {
            "index": 4,
            "x": 0.22,
            "y": 0.33
          },
          {
            "index": 5,
            "x": 0.4,
            "y": 0.33
          },
          {
            "index": 6,
            "x": 0.6,
            "y": 0.33
          },
          {
            "index": 7,
            "x": 0.78,
            "y": 0.33
          },
          {
            "index": 8,
            "x": 0.22,
            "y": 0.5
          },
          {
            "index": 9,
            "x": 0.4,
            "y": 0.5
          },
          {
            "index": 10,
            "x": 0.6,
            "y": 0.5
          },
          {
            "index": 11,
            "x": 0.78,
            "y": 0.5
          },
          {
            "index": 12,
            "x": 0.22,
            "y": 0.67
          },
          {
            "index": 13,
            "x": 0.4,
            "y": 0.67
          },
          {
            "index": 14,
            "x": 0.6,
            "y": 0.67
          },
          {
            "index": 15,
            "x": 0.78,
            "y": 0.67
          },
          {
            "index": 16,
            "x": 0.22,
            "y": 0.84
          },
          {
            "index": 17,
            "x": 0.4,
            "y": 0.84
          },
          {
            "index": 18,
            "x": 0.6,
            "y": 0.84
          },
          {
            "index": 19,
            "x": 0.78,
            "y": 0.84
          }
        ]
      }
    },
    "tracks": [
      {
        "enable": true,
        "effects": [
          {
            "name": "",
            "startTime": 0,
            "offsetTime": 320,
            "modes": {
              "VestFront": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 320,
                      "playbackType": "NONE",
                      "pointList": []
                    }
                  ]
                },
                "pathMode": {
                  "feedback": [
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.65,
                          "time": 0,
                          "x": 0.32,
                          "y": 0.75
                        },
                        {
                          "intensity": 0.75,
                          "time": 320,
                          "x": 0.32,
                          "y": 0.3
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.65,
                          "time": 0,
                          "x": 0.68,
                          "y": 0.75
                        },
                        {
                          "intensity": 0.75,
                          "time": 320,
                          "x": 0.68,
                          "y": 0.3
                        }
                      ]
                    }
                  ]
                },
                "mode": "PATH_MODE"
              },
              "VestBack": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 320,
                      "playbackType": "NONE",
                      "pointList": []
                    }
                  ]
                },
                "pathMode": {
                  "feedback": [
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.95,
                          "time": 0,
                          "x": 0.24,
                          "y": 0.9
                        },
                        {
                          "intensity": 1.0,
                          "time": 320,
                          "x": 0.24,
                          "y": 0.16
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.95,
                          "time": 0,
                          "x": 0.5,
                          "y": 0.9
                        },
                        {
                          "intensity": 1.0,
                          "time": 320,
                          "x": 0.5,
                          "y": 0.16
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.95,
                          "time": 0,
                          "x": 0.76,
                          "y": 0.9
                        },
                        {
                          "intensity": 1.0,
                          "time": 320,
                          "x": 0.76,
                          "y": 0.16
                        }
                      ]
                    }
                  ]
                },
                "mode": "PATH_MODE"
              }
            }
          }
        ]
      }
    ]
  }
}